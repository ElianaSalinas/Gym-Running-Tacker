using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;

namespace GymTracker.App.Features.Workout.ViewModels;

/// <summary>
/// Biblioteca de ejercicios. Modo normal: tocar abre la ficha.
/// Modo elegir ("add" a un día, "alt" como alternativa): tocar elige y vuelve.
/// </summary>
public partial class ExerciseLibraryViewModel(
    IExerciseRepository exercises,
    IRepository<MuscleGroup> muscles,
    IRoutineRepository routines,
    IRepository<RoutineExercise> routineExercises,
    ISessionRepository sessions,
    StartupTasks startup) : ObservableObject, IQueryAttributable
{
    private const string All = "Todos";
    private string _mode = "";
    private Guid _targetId;
    private List<MuscleGroup> _muscles = [];
    private CancellationTokenSource? _debounce;
    private bool _ready;

    public ObservableCollection<ExerciseSummary> Results { get; } = [];
    public string Attribution => ExerciseMedia.Attribution;
    public ObservableCollection<string> MuscleOptions { get; } = [All];
    public ObservableCollection<string> EquipmentOptions { get; } = [All];
    public IReadOnlyList<string> TypeOptions { get; } = [All, "Fuerza", "Peso corporal", "Cardio"];

    [ObservableProperty]
    public partial string Title { get; set; } = "Ejercicios";

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    public partial int MuscleIndex { get; set; }

    [ObservableProperty]
    public partial int EquipmentIndex { get; set; }

    [ObservableProperty]
    public partial int TypeIndex { get; set; }

    [ObservableProperty]
    public partial string Count { get; set; } = "";

    [ObservableProperty]
    public partial bool IsPicking { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _mode = query.TryGetValue("mode", out var m) ? (string)m : "";
        if (query.TryGetValue("targetId", out var id) && id is Guid g) _targetId = g;
        IsPicking = _mode is "add" or "alt" or "sessionadd" or "sessionswap";
        Title = _mode switch { "add" => "Añadir ejercicio", "alt" => "Elegir alternativa", "sessionadd" => "Añadir al entreno", "sessionswap" => "Cambiar ejercicio", _ => "Ejercicios" };
    }

    partial void OnSearchTextChanged(string value) => Debounced();
    partial void OnMuscleIndexChanged(int value) => Debounced();
    partial void OnEquipmentIndexChanged(int value) => Debounced();
    partial void OnTypeIndexChanged(int value) => Debounced();

    [RelayCommand]
    private async Task LoadAsync()
    {
        var error = await startup.EnsureAsync();
        if (error is not null) { Count = error; return; }

        if (!_ready)
        {
            var list = await muscles.ListAsync();
            _muscles = list.IsSuccess ? list.Value!.OrderBy(x => x.SortOrder).ToList() : [];
            foreach (var muscle in _muscles) MuscleOptions.Add(muscle.Name);
            var equipment = await exercises.ListEquipmentAsync();
            if (equipment.IsSuccess) foreach (var e in equipment.Value!) EquipmentOptions.Add(e);
            _ready = true;
        }
        await SearchAsync();
    }

    private async void Debounced()
    {
        if (!_ready) return;
        _debounce?.Cancel();
        var cts = _debounce = new CancellationTokenSource();
        try { await Task.Delay(250, cts.Token); }
        catch (TaskCanceledException) { return; }
        await SearchAsync();
    }

    private async Task SearchAsync()
    {
        var filter = new ExerciseFilter(
            Text: SearchText,
            MuscleGroupId: MuscleIndex > 0 ? _muscles[MuscleIndex - 1].Id : null,
            Equipment: EquipmentIndex > 0 ? EquipmentOptions[EquipmentIndex] : null,
            Type: TypeIndex switch { 1 => ExerciseType.Strength, 2 => ExerciseType.BodyWeight, 3 => ExerciseType.Cardio, _ => null });
        var result = await exercises.SearchAsync(filter);
        if (!result.IsSuccess) { Count = result.Error!; return; }

        Results.Clear();
        foreach (var e in result.Value!) Results.Add(e);
        Count = result.Value!.Count == 1 ? "1 ejercicio" : $"{result.Value!.Count} ejercicios";
    }

    [RelayCommand]
    private async Task SelectAsync(ExerciseSummary item)
    {
        switch (_mode)
        {
            case "add":
                var added = await routines.AddExerciseAsync(_targetId, item.Id);
                if (!added.IsSuccess) { Count = added.Error!; return; }
                await Shell.Current.GoToAsync("..");
                break;
            case "alt":
                var row = await routineExercises.GetAsync(_targetId);
                if (!row.IsSuccess) { Count = row.Error!; return; }
                row.Value!.AlternativeExerciseId = item.Id;
                await routineExercises.SaveAsync(row.Value!);
                await Shell.Current.GoToAsync("..");
                break;
            case "sessionadd":
                var inSession = await sessions.AddExerciseAsync(_targetId, item.Id);
                if (!inSession.IsSuccess) { Count = inSession.Error!; return; }
                await Shell.Current.GoToAsync("..");
                break;
            case "sessionswap":
                var swapped = await sessions.ReplaceExerciseAsync(_targetId, item.Id);
                if (!swapped.IsSuccess) { Count = swapped.Error!; return; }
                await Shell.Current.GoToAsync("..");
                break;
            default:
                await Shell.Current.GoToAsync("exercise", new Dictionary<string, object> { ["id"] = item.Id });
                break;
        }
    }

    [RelayCommand]
    private Task NewAsync() => Shell.Current.GoToAsync("exerciseedit");

    public static string TypeName(ExerciseType type) => TrainingText.TypeName(type);
}
