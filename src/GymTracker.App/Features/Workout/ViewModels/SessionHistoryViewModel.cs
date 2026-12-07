using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Workout.ViewModels;

public sealed record SessionRow(Guid Id, string Name, string When, string Info);

public sealed record SessionSetLine(string Label, string Text);

public sealed record SessionExerciseBlock(string Name, string Subtitle, IReadOnlyList<SessionSetLine> Sets);

public static class SessionText
{
    public static string When(DateTime startedUtc) =>
        DateTime.SpecifyKind(startedUtc, DateTimeKind.Utc).ToLocalTime().ToString("ddd d MMM · HH:mm");

    public static string Info(SessionSummary s, MassUnit unit) =>
        $"{SessionCalculations.Duration(s.Duration)} · {s.SetsDone} series · " +
        $"{NumberText.Format(UnitConverter.MassFromSi(s.VolumeKg, unit), 0)} {UnitConverter.Label(unit)}";

    public static string Set(SetEntry s, MassUnit unit)
    {
        var reps = s.Reps?.ToString() ?? "?";
        var text = s.WeightKg is { } kg && kg > 0
            ? $"{NumberText.Format(UnitConverter.MassFromSi(kg, unit), 2)} {UnitConverter.Label(unit)} × {reps}"
            : $"{reps} rep.";
        if (s.Rir is { } rir) text += $" · RIR {rir}";
        if (s.Rpe is { } rpe) text += $" · RPE {NumberText.Format(rpe)}";
        if (!string.IsNullOrWhiteSpace(s.Note)) text += $" · {s.Note}";
        return text;
    }
}

/// <summary>Entrenamientos terminados, del más reciente al más antiguo.</summary>
public partial class SessionHistoryViewModel(ISessionRepository sessions, ProfileService profiles) : ObservableObject
{
    public ObservableCollection<SessionRow> Items { get; } = [];

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var unit = (await profiles.GetAsync()).WeightUnit;
        var list = await sessions.ListHistoryAsync(200);
        if (!list.IsSuccess) { Error = list.Error; return; }
        Items.Clear();
        foreach (var s in list.Value!)
            Items.Add(new SessionRow(s.Id, s.Name, SessionText.When(s.StartedAt), SessionText.Info(s, unit)));
        IsEmpty = Items.Count == 0;
    }

    [RelayCommand]
    private Task OpenAsync(SessionRow row) =>
        Shell.Current.GoToAsync("sessionsummary", new Dictionary<string, object> { ["id"] = row.Id });
}

/// <summary>Detalle de un entrenamiento terminado (solo lectura).</summary>
public partial class SessionSummaryViewModel(ISessionRepository sessions, ProfileService profiles) : ObservableObject, IQueryAttributable
{
    private Guid _id;

    public ObservableCollection<SessionExerciseBlock> Exercises { get; } = [];

    [ObservableProperty]
    public partial string Title { get; set; } = "Entrenamiento";

    [ObservableProperty]
    public partial string When { get; set; } = "";

    [ObservableProperty]
    public partial string Info { get; set; } = "";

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
        var unit = (await profiles.GetAsync()).WeightUnit;
        var detail = await sessions.GetDetailAsync(_id);
        if (!detail.IsSuccess) { Error = detail.Error; return; }
        var d = detail.Value!;
        Title = d.Session.Name;
        When = SessionText.When(d.Session.StartedAt);
        Notes = d.Session.Notes;

        var sets = d.Exercises.SelectMany(x => x.Sets).ToList();
        var end = d.Session.EndedAt ?? d.Session.StartedAt;
        Info = SessionText.Info(new SessionSummary(d.Session.Id, d.Session.Name, d.Session.StartedAt, end - d.Session.StartedAt,
            sets.Count(s => s.IsDone), SessionCalculations.Volume(sets)), unit);

        Exercises.Clear();
        foreach (var x in d.Exercises)
            Exercises.Add(new SessionExerciseBlock(
                x.ExerciseName,
                x.ReplacedName is null ? "" : $"En lugar de {x.ReplacedName}",
                x.Sets.Where(s => s.IsDone).Select((s, i) => new SessionSetLine(
                    s.Kind switch { SetKind.Warmup => "C", SetKind.Drop => "D", _ => (s.SetIndex + 1).ToString() },
                    SessionText.Set(s, unit))).ToList()));
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (!await Shell.Current.DisplayAlertAsync("Borrar entrenamiento",
                $"¿Borrar «{Title}»? Se guarda 30 días en la papelera.", "Borrar", "Cancelar"))
            return;
        await sessions.DeleteAsync(_id);
        await Shell.Current.GoToAsync("..");
    }
}
