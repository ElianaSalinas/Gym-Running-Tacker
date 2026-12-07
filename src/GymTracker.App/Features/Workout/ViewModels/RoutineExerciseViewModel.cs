using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;

namespace GymTracker.App.Features.Workout.ViewModels;

/// <summary>Series objetivo de un ejercicio dentro de un día, y su alternativa.</summary>
public partial class RoutineExerciseViewModel(IRepository<RoutineExercise> items, IExerciseRepository exercises)
    : ObservableObject, IQueryAttributable
{
    public static readonly IReadOnlyList<int> RestChoices = [0, 30, 45, 60, 75, 90, 120, 150, 180, 240, 300];

    private Guid _id;
    private RoutineExercise? _item;

    public IReadOnlyList<string> RestOptions { get; } = RestChoices.Select(s => s == 0 ? "Sin descanso" : TrainingText.Rest(s)).ToList();

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial double Sets { get; set; } = 3;

    [ObservableProperty]
    public partial double RepsMin { get; set; } = 8;

    [ObservableProperty]
    public partial double RepsMax { get; set; } = 12;

    [ObservableProperty]
    public partial int RestIndex { get; set; }

    [ObservableProperty]
    public partial string Notes { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAlternative))]
    public partial string Alternative { get; set; } = "";

    [ObservableProperty]
    public partial string Error { get; set; } = "";

    public bool HasAlternative => Alternative.Length > 0;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var id) && id is Guid g) _id = g;
    }

    partial void OnRepsMinChanged(double value) { if (value > RepsMax) RepsMax = value; }
    partial void OnRepsMaxChanged(double value) { if (value < RepsMin) RepsMin = value; }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var item = await items.GetAsync(_id);
        if (!item.IsSuccess) { Error = item.Error!; return; }
        _item = item.Value!;
        var exercise = await exercises.GetAsync(_item.ExerciseId);
        Name = exercise.IsSuccess ? exercise.Value!.Name : "(ejercicio borrado)";
        Sets = _item.TargetSets;
        RepsMax = _item.TargetRepsMax;
        RepsMin = _item.TargetRepsMin;
        RestIndex = Nearest(_item.RestSeconds);
        Notes = _item.Notes;
        Alternative = _item.AlternativeExerciseId is { } alt && (await exercises.GetAsync(alt)) is { IsSuccess: true } a
            ? a.Value!.Name : "";
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (_item is null) return;
        _item.TargetSets = (int)Sets;
        _item.TargetRepsMin = (int)RepsMin;
        _item.TargetRepsMax = (int)RepsMax;
        _item.RestSeconds = RestChoices[Math.Clamp(RestIndex, 0, RestChoices.Count - 1)];
        _item.Notes = Notes.Trim();
        if (TrainingText.Validate(_item) is { } error) { Error = error; return; }
        var saved = await items.SaveAsync(_item);
        if (!saved.IsSuccess) { Error = saved.Error!; return; }
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task ChooseAlternativeAsync()
    {
        await SaveSilentlyAsync();
        await Shell.Current.GoToAsync("library", new Dictionary<string, object> { ["mode"] = "alt", ["targetId"] = _id });
    }

    [RelayCommand]
    private async Task ClearAlternativeAsync()
    {
        if (_item is null) return;
        _item.AlternativeExerciseId = null;
        await items.SaveAsync(_item);
        Alternative = "";
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RemoveAsync() => UiGuard.RunAsync("Quitar ejercicio", async () =>
    {
        var ok = await UiGuard.ConfirmAsync("Quitar ejercicio", $"¿Quitar «{Name}» de este día?", "Quitar");
        if (!ok) return;
        var removed = await items.DeleteAsync(_id);
        if (!removed.IsSuccess) { Error = removed.Error!; return; }
        _item = null;
        await Shell.Current.GoToAsync("..");
    });

    /// <summary>Guarda lo escrito antes de ir a elegir la alternativa, para no perderlo.</summary>
    private async Task SaveSilentlyAsync()
    {
        if (_item is null) return;
        _item.TargetSets = (int)Sets;
        _item.TargetRepsMin = (int)RepsMin;
        _item.TargetRepsMax = (int)RepsMax;
        _item.RestSeconds = RestChoices[Math.Clamp(RestIndex, 0, RestChoices.Count - 1)];
        _item.Notes = Notes.Trim();
        if (TrainingText.Validate(_item) is null) await items.SaveAsync(_item);
    }

    private static int Nearest(int seconds) =>
        RestChoices.Select((s, i) => (Diff: Math.Abs(s - seconds), i)).MinBy(x => x.Diff).i;
}
