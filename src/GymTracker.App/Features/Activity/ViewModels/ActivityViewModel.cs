using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Activity;
using GymTracker.Core.Entities;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Activity.ViewModels;

public sealed record StepDayRow(DateTime Day, string Label, string Steps, string Detail, double Progress, bool IsManual);

public static class ActivityText
{
    public static string Steps(long steps) => steps.ToString("N0", CultureInfo.CurrentCulture);

    public static string Distance(double meters, DistanceUnit unit) =>
        $"{NumberText.Format(UnitConverter.DistanceFromMeters(meters, unit), 2)} {UnitConverter.Label(unit)}";

    public static string Day(DateTime day)
    {
        var today = DateTime.Today;
        if (day.Date == today) return "Hoy";
        if (day.Date == today.AddDays(-1)) return "Ayer";
        return day.ToString("ddd d MMM", CultureInfo.CurrentCulture);
    }
}

/// <summary>Pasos (HU-A1): hoy, últimos 14 días, conexión con Health Connect y registro manual (RF-09).</summary>
public partial class ActivityViewModel(
    IActivityRepository activity,
    IHealthDataSource health,
    ActivitySync sync,
    ProfileService profiles) : ObservableObject
{
    private UserProfile _profile = new();
    private HealthStatus _status;

    public ObservableCollection<StepDayRow> Days { get; } = [];

    [ObservableProperty] public partial string StepsText { get; set; } = "0";
    [ObservableProperty] public partial string GoalText { get; set; } = "";
    [ObservableProperty] public partial double Progress { get; set; }
    [ObservableProperty] public partial string DistanceText { get; set; } = "";
    [ObservableProperty] public partial string KcalText { get; set; } = "";
    [ObservableProperty] public partial string MinutesText { get; set; } = "";
    [ObservableProperty] public partial string SourceText { get; set; } = "";
    [ObservableProperty] public partial string StreakText { get; set; } = "";
    [ObservableProperty] public partial string StatusText { get; set; } = "";
    [ObservableProperty] public partial string StatusAction { get; set; } = "";
    [ObservableProperty] public partial bool HasStatusAction { get; set; }
    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial string? Error { get; set; }

    [RelayCommand]
    private async Task LoadAsync() => await RefreshAsync(force: false);

    [RelayCommand]
    private Task RefreshNowAsync() => RefreshAsync(force: true);

    private async Task RefreshAsync(bool force)
    {
        IsBusy = true;
        try
        {
            _profile = await profiles.GetAsync();
            var (status, syncError) = await sync.SyncAsync(force);
            _status = status;
            ShowStatus(status);
            Error = syncError;
            await ShowDataAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowStatus(HealthStatus status)
    {
        (StatusText, StatusAction) = status switch
        {
            HealthStatus.Ready => ("Conectado a Health Connect. Los pasos se actualizan al abrir la app.", "Permisos"),
            HealthStatus.NoPermission => ("Para ver tus pasos sin abrir otra app, permite que Gym Running Tracker lea pasos de Health Connect. Mientras tanto puedes registrarlos a mano.", "Conectar"),
            HealthStatus.NeedsInstall => ("Health Connect no está instalado o está desactualizado. Instálalo desde Play Store, o registra los pasos a mano.", "Instalar"),
            _ => ("Este teléfono no puede usar Health Connect. Registra los pasos a mano.", ""),
        };
        HasStatusAction = StatusAction.Length > 0;
    }

    private async Task ShowDataAsync()
    {
        var today = DateTime.Today;
        var list = await activity.ListAsync(today.AddDays(-60), today);
        if (!list.IsSuccess) { Error = list.Error; return; }
        var rows = list.Value!;
        var goal = Math.Max(1, _profile.StepGoal);
        var unit = _profile.DistanceUnit;

        var t = rows.FirstOrDefault(r => r.Day.Date == today);
        StepsText = ActivityText.Steps(t?.Steps ?? 0);
        GoalText = $"de {ActivityText.Steps(goal)} pasos";
        Progress = Math.Clamp((t?.Steps ?? 0) / (double)goal, 0, 1);
        DistanceText = ActivityText.Distance(t?.DistanceM ?? 0, unit);
        KcalText = $"{NumberText.Format(t?.ActiveKcal ?? 0, 0)} kcal activas";
        MinutesText = $"{NumberText.Format(t?.ActiveMin ?? 0, 0)} min de ejercicio";
        SourceText = t switch
        {
            null => "Sin datos de hoy",
            { Source: ActivitySource.Manual } => "Registrado a mano",
            { SyncedAt: { } at } => $"Health Connect · actualizado {DateTime.SpecifyKind(at, DateTimeKind.Utc).ToLocalTime():HH:mm}",
            _ => "Health Connect",
        };
        var streak = ActivityMath.Streak(rows, goal, today);
        StreakText = streak switch { 0 => "", 1 => "1 día seguido cumpliendo el objetivo", _ => $"{streak} días seguidos cumpliendo el objetivo" };

        Days.Clear();
        for (var i = 0; i < 14; i++)
        {
            var day = today.AddDays(-i);
            var r = rows.FirstOrDefault(x => x.Day.Date == day);
            var steps = r?.Steps ?? 0;
            Days.Add(new StepDayRow(day, ActivityText.Day(day), ActivityText.Steps(steps),
                r is null ? "—" : ActivityText.Distance(r.DistanceM, unit) + (r.Source == ActivitySource.Manual ? " · a mano" : ""),
                Math.Clamp(steps / (double)goal, 0, 1), r?.Source == ActivitySource.Manual));
        }
    }

    [RelayCommand]
    private async Task StatusActionAsync()
    {
        switch (_status)
        {
            case HealthStatus.NoPermission:
                var after = await health.RequestPermissionAsync();
                if (after != HealthStatus.Ready)
                    Error = "No se dio permiso. Puedes darlo luego desde aquí o en los ajustes de Health Connect.";
                await RefreshAsync(force: true);
                break;
            case HealthStatus.NeedsInstall:
                health.OpenInstall();
                break;
            case HealthStatus.Ready:
                health.OpenSettings();
                break;
        }
    }

    [RelayCommand]
    private async Task EditDayAsync(StepDayRow row)
    {
        var page = Shell.Current.CurrentPage;
        if (row.IsManual && _status == HealthStatus.Ready)
        {
            const string edit = "Editar a mano", back = "Volver a usar Health Connect";
            var choice = await page.DisplayActionSheetAsync(row.Label, "Cancelar", null, edit, back);
            if (choice == back)
            {
                await activity.ClearManualAsync(row.Day);
                await RefreshAsync(force: true);
                return;
            }
            if (choice != edit) return;
        }
        else if (!row.IsManual && _status == HealthStatus.Ready
                 && !await Shell.Current.DisplayAlertAsync("Registrar a mano",
                     "Este día viene de Health Connect. Si lo escribes a mano, se dejará de actualizar solo.", "Escribir", "Cancelar"))
        {
            return;
        }
        await EnterManualAsync(row.Day);
    }

    /// <summary>Pasos a mano para un día (también lo usa "+ Registrar > Pasos").</summary>
    public async Task<bool> EnterManualAsync(DateTime day)
    {
        _profile = await profiles.GetAsync();
        var page = Shell.Current.CurrentPage;
        var existing = (await activity.GetDayAsync(day)).Value;
        var stepsText = await page.DisplayPromptAsync($"Pasos · {ActivityText.Day(day)}", "¿Cuántos pasos?", "Siguiente", "Cancelar",
            keyboard: Keyboard.Numeric, initialValue: existing?.Steps > 0 ? existing.Steps.ToString() : "", maxLength: 6);
        if (stepsText is null) return false;
        if (!long.TryParse(stepsText.Trim().Replace(".", "").Replace(",", ""), out var steps)) { Error = "Escribe los pasos como número entero."; return false; }

        var unit = _profile.DistanceUnit;
        var estimate = ActivityMath.EstimateDistanceM(steps, _profile.HeightCm);
        var distanceText = await page.DisplayPromptAsync("Distancia (opcional)",
            $"En {UnitConverter.Label(unit)}. Vacío = estimar ({ActivityText.Distance(estimate, unit)} según tu altura).",
            "Guardar", "Cancelar", keyboard: Keyboard.Numeric, maxLength: 6);
        if (distanceText is null) return false;
        var meters = estimate;
        if (distanceText.Trim().Length > 0)
        {
            if (!NumberText.TryParse(distanceText, out var d)) { Error = "La distancia no es un número."; return false; }
            meters = UnitConverter.DistanceToMeters(d, unit);
        }

        var saved = await activity.SaveManualAsync(day, steps, meters, existing?.ActiveKcal ?? 0, existing?.ActiveMin ?? 0);
        if (!saved.IsSuccess) { Error = saved.Error; return false; }
        Error = null;
        await ShowDataAsync();
        return true;
    }

    [RelayCommand]
    private async Task GoalAsync()
    {
        var page = Shell.Current.CurrentPage;
        var text = await page.DisplayPromptAsync("Objetivo diario", "Pasos al día", "Guardar", "Cancelar",
            keyboard: Keyboard.Numeric, initialValue: _profile.StepGoal.ToString(), maxLength: 6);
        if (text is null) return;
        if (!int.TryParse(text.Trim().Replace(".", ""), out var goal) || goal is < 100 or > 100_000)
        {
            Error = "El objetivo va de 100 a 100.000 pasos.";
            return;
        }
        _profile.StepGoal = goal;
        await profiles.SaveAsync(_profile);
        await ShowDataAsync();
    }

    [RelayCommand]
    private async Task UnitAsync()
    {
        const string km = "Kilómetros (km)", mi = "Millas (mi)";
        var choice = await Shell.Current.CurrentPage.DisplayActionSheetAsync("Unidad de distancia", "Cancelar", null, km, mi);
        if (choice is not (km or mi)) return;
        _profile.DistanceUnit = choice == mi ? DistanceUnit.Mi : DistanceUnit.Km;
        await profiles.SaveAsync(_profile);
        await ShowDataAsync();
    }
}
