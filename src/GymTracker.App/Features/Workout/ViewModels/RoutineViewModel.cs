using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;

namespace GymTracker.App.Features.Workout.ViewModels;

public sealed record DayRow(Guid Id, string Name, string Info);

/// <summary>Editar una rutina: nombre, notas y días (añadir, reordenar arrastrando). Duplicar y borrar (HU-B4).</summary>
public partial class RoutineViewModel(IRoutineRepository routines) : ObservableObject, IQueryAttributable
{
    private Guid _id;
    private Routine? _routine;

    public ObservableCollection<DayRow> Days { get; } = [];

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Notes { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var id) && id is Guid g) _id = g;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var detail = await routines.GetDetailAsync(_id);
        if (!detail.IsSuccess) { Error = detail.Error; return; }
        _routine = detail.Value!.Routine;
        Name = _routine.Name;
        Notes = _routine.Notes;

        Days.Clear();
        foreach (var d in detail.Value!.Days)
        {
            var weekday = d.Day.Weekday is { } w ? TrainingText.WeekdayNames[w] + " · " : "";
            var names = d.Exercises.Count == 0 ? "Sin ejercicios" : string.Join(", ", d.Exercises.Select(e => e.ExerciseName));
            Days.Add(new DayRow(d.Day.Id, d.Day.Name, weekday + names));
        }
    }

    /// <summary>Guarda nombre y notas si cambiaron (se llama al salir de la pantalla).</summary>
    [RelayCommand]
    private async Task SaveAsync()
    {
        if (_routine is null) return;
        var name = Name.Trim();
        if (name.Length == 0) { Name = _routine.Name; return; }
        if (name == _routine.Name && Notes == _routine.Notes) return;
        _routine.Name = name;
        _routine.Notes = Notes;
        await routines.SaveAsync(_routine);
    }

    [RelayCommand]
    private async Task AddDayAsync()
    {
        var day = await routines.AddDayAsync(_id, $"Día {Days.Count + 1}");
        if (!day.IsSuccess) { Error = day.Error; return; }
        await Shell.Current.GoToAsync("routineday", new Dictionary<string, object> { ["id"] = day.Value!.Id });
    }

    [RelayCommand]
    private Task OpenDayAsync(DayRow row) =>
        Shell.Current.GoToAsync("routineday", new Dictionary<string, object> { ["id"] = row.Id });

    /// <summary>Llamado al soltar un día arrastrado: guarda el orden que quedó en pantalla.</summary>
    public async Task SaveDayOrderAsync()
    {
        var result = await routines.ReorderDaysAsync(_id, Days.Select(d => d.Id).ToList());
        if (!result.IsSuccess) { Error = result.Error; await LoadAsync(); }
    }

    [RelayCommand]
    private async Task DuplicateAsync()
    {
        await SaveAsync();
        var name = await Shell.Current.CurrentPage.DisplayPromptAsync("Duplicar rutina", "Nombre de la copia",
            "Duplicar", "Cancelar", initialValue: $"{Name} (copia)", maxLength: 60);
        if (string.IsNullOrWhiteSpace(name)) return;
        var copy = await routines.DuplicateAsync(_id, name.Trim());
        if (!copy.IsSuccess) { Error = copy.Error; return; }
        _id = copy.Value!.Id;
        await LoadAsync();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task DeleteAsync() => UiGuard.RunAsync("Borrar rutina", async () =>
    {
        var ok = await UiGuard.ConfirmAsync("Borrar rutina",
            $"¿Borrar «{Name}» con sus días? Se guarda 30 días en la papelera.", "Borrar");
        if (!ok) return;
        var deleted = await routines.DeleteAsync(_id);
        if (!deleted.IsSuccess) { Error = deleted.Error; await UiGuard.AlertAsync("No se pudo borrar", deleted.Error!); return; }
        _routine = null;
        await Shell.Current.GoToAsync("..");
    });

    /// <summary>Borra un día desde la lista (botón ✕), sin entrar en él.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task DeleteDayAsync(DayRow row) => UiGuard.RunAsync("Borrar día", async () =>
    {
        var ok = await UiGuard.ConfirmAsync("Borrar día",
            $"¿Borrar «{row.Name}» y sus ejercicios? Se guarda 30 días en la papelera.", "Borrar");
        if (!ok) return;
        var deleted = await routines.DeleteDayCascadeAsync(row.Id);
        if (!deleted.IsSuccess) { Error = deleted.Error; return; }
        Days.Remove(row);
    });
}
