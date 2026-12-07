using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;

namespace GymTracker.App.Features.Workout.ViewModels;

public sealed record RoutineRow(Guid Id, string Name, string Info);

/// <summary>Pestaña Entrenar: empezar o retomar el entreno, rutinas, historial y biblioteca.</summary>
public partial class WorkoutHomeViewModel(
    IRoutineRepository routines,
    ISessionRepository sessions,
    SessionLauncher launcher,
    StartupTasks startup) : ObservableObject
{
    private Guid? _activeId;

    [ObservableProperty]
    public partial string? ActiveSession { get; set; }

    public ObservableCollection<RoutineRow> Routines { get; } = [];

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = await startup.EnsureAsync();
        var list = await routines.ListSummariesAsync();
        if (!list.IsSuccess) { Error = list.Error; return; }

        Routines.Clear();
        foreach (var r in list.Value!)
        {
            var days = r.Days == 1 ? "1 día" : $"{r.Days} días";
            var exercises = r.Exercises == 1 ? "1 ejercicio" : $"{r.Exercises} ejercicios";
            Routines.Add(new RoutineRow(r.Id, r.Name, $"{days} · {exercises}"));
        }
        IsEmpty = Routines.Count == 0;

        var active = (await sessions.GetActiveAsync()).Value;
        _activeId = active?.Id;
        ActiveSession = active is null ? null : $"En curso: {active.Name}";
    }

    [RelayCommand]
    private Task RunAsync() => Shell.Current.GoToAsync("//workout/run");

    [RelayCommand]
    private async Task StartAsync()
    {
        if (_activeId is { } id) await SessionLauncher.OpenAsync(id);
        else await launcher.PickAndStartAsync();
    }

    [RelayCommand]
    private Task HistoryAsync() => Shell.Current.GoToAsync("history");

    [RelayCommand]
    private async Task NewRoutineAsync()
    {
        var name = await Shell.Current.CurrentPage.DisplayPromptAsync("Nueva rutina", "Nombre de la rutina",
            "Crear", "Cancelar", "Ej.: Torso / Pierna", maxLength: 60);
        if (string.IsNullOrWhiteSpace(name)) return;

        var routine = await routines.SaveAsync(new Routine { Name = name.Trim() });
        if (!routine.IsSuccess) { Error = routine.Error; return; }
        await routines.AddDayAsync(routine.Value!.Id, "Día 1");
        await Shell.Current.GoToAsync("routine", new Dictionary<string, object> { ["id"] = routine.Value!.Id });
    }

    [RelayCommand]
    private Task OpenAsync(RoutineRow row) =>
        Shell.Current.GoToAsync("routine", new Dictionary<string, object> { ["id"] = row.Id });

    [RelayCommand]
    private Task LibraryAsync() => Shell.Current.GoToAsync("library");
}
