using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;

namespace GymTracker.App.Features.Workout.ViewModels;

public sealed record DayExerciseRow(Guid Id, string Name, string Target, string Alternative);

/// <summary>Un día de la rutina: ejercicios en orden (arrastrar para reordenar), añadir y configurar.</summary>
public partial class RoutineDayViewModel(
    IRoutineRepository routines, IRepository<RoutineDay> days, IRepository<RoutineExercise> items, SessionLauncher launcher)
    : ObservableObject, IQueryAttributable
{
    private Guid _id;
    private RoutineDay? _day;
    private string _routineName = "";

    public ObservableCollection<DayExerciseRow> Exercises { get; } = [];

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    [ObservableProperty]
    public partial string Weekday { get; set; } = "";

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var id) && id is Guid g) _id = g;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var day = await days.GetAsync(_id);
        if (!day.IsSuccess) { Error = day.Error; return; }
        _day = day.Value!;
        Title = _day.Name;
        Weekday = _day.Weekday is { } w ? $"Se hace el {TrainingText.WeekdayNames[w].ToLowerInvariant()}" : "Sin día fijo de la semana";

        var detail = await routines.GetDetailAsync(_day.RoutineId);
        if (!detail.IsSuccess) { Error = detail.Error; return; }
        _routineName = detail.Value!.Routine.Name;
        Exercises.Clear();
        foreach (var e in detail.Value!.Days.FirstOrDefault(d => d.Day.Id == _id)?.Exercises ?? [])
            Exercises.Add(new DayExerciseRow(e.Item.Id, e.ExerciseName, TrainingText.Target(e.Item),
                e.AlternativeName is null ? "" : $"Alternativa: {e.AlternativeName}"));
        IsEmpty = Exercises.Count == 0;
    }

    public async Task SaveOrderAsync()
    {
        var result = await routines.ReorderExercisesAsync(_id, Exercises.Select(e => e.Id).ToList());
        if (!result.IsSuccess) { Error = result.Error; await LoadAsync(); }
    }

    [RelayCommand]
    private async Task StartAsync()
    {
        if (Exercises.Count == 0) { Error = "Añade al menos un ejercicio antes de empezar."; return; }
        await launcher.StartAsync(_id, $"{_routineName} · {Title}");
    }

    [RelayCommand]
    private Task AddAsync() =>
        Shell.Current.GoToAsync("library", new Dictionary<string, object> { ["mode"] = "add", ["targetId"] = _id });

    [RelayCommand]
    private Task OpenAsync(DayExerciseRow row) =>
        Shell.Current.GoToAsync("routineexercise", new Dictionary<string, object> { ["id"] = row.Id });

    [RelayCommand]
    private async Task RenameAsync()
    {
        if (_day is null) return;
        var name = await Shell.Current.CurrentPage.DisplayPromptAsync("Nombre del día", "Ej.: Pierna, Empuje, Día A",
            "Guardar", "Cancelar", initialValue: _day.Name, maxLength: 40);
        if (string.IsNullOrWhiteSpace(name)) return;
        _day.Name = name.Trim();
        await days.SaveAsync(_day);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task SetWeekdayAsync()
    {
        if (_day is null) return;
        const string none = "Sin día fijo";
        var choice = await Shell.Current.CurrentPage.DisplayActionSheetAsync("Día de la semana", "Cancelar", null,
            [.. TrainingText.WeekdayNames.Skip(1), TrainingText.WeekdayNames[0], none]);
        if (choice is null or "Cancelar") return;
        _day.Weekday = choice == none ? null : TrainingText.WeekdayNames.ToList().IndexOf(choice);
        await days.SaveAsync(_day);
        await LoadAsync();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task DeleteAsync() => UiGuard.RunAsync("Borrar día", async () =>
    {
        var ok = await UiGuard.ConfirmAsync("Borrar día",
            $"¿Borrar «{Title}» y sus ejercicios? Se guarda 30 días en la papelera.", "Borrar");
        if (!ok) return;
        var deleted = await routines.DeleteDayCascadeAsync(_id);
        if (!deleted.IsSuccess) { Error = deleted.Error; return; }
        await Shell.Current.GoToAsync("..");
    });

    /// <summary>Quita un ejercicio del día desde la lista (botón ✕).</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RemoveAsync(DayExerciseRow row) => UiGuard.RunAsync("Quitar ejercicio", async () =>
    {
        var ok = await UiGuard.ConfirmAsync("Quitar ejercicio", $"¿Quitar «{row.Name}» de este día?", "Quitar");
        if (!ok) return;
        var removed = await items.DeleteAsync(row.Id);
        if (!removed.IsSuccess) { Error = removed.Error; return; }
        Exercises.Remove(row);
        IsEmpty = Exercises.Count == 0;
    });
}
