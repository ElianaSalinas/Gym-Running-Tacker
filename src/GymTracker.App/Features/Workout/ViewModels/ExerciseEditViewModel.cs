using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;

namespace GymTracker.App.Features.Workout.ViewModels;

/// <summary>Crear o editar un ejercicio propio, o una variante de otro (RF-02).</summary>
public partial class ExerciseEditViewModel(IExerciseRepository exercises, IRepository<MuscleGroup> muscleRepo)
    : ObservableObject, IQueryAttributable
{
    private const string OtherEquipment = "Otro…";
    private Exercise _exercise = new() { IsCustom = true };
    private Guid? _editId;
    private Guid? _parentId;

    public ObservableCollection<MuscleGroup> Muscles { get; } = [];
    public ObservableCollection<object> PrimarySelected { get; } = [];
    public ObservableCollection<object> SecondarySelected { get; } = [];
    public ObservableCollection<string> EquipmentOptions { get; } = [];
    public IReadOnlyList<string> TypeOptions { get; } = ["Fuerza", "Cardio", "Peso corporal"];

    [ObservableProperty]
    public partial string Title { get; set; } = "Nuevo ejercicio";

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial int TypeIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOtherEquipment))]
    public partial int EquipmentIndex { get; set; } = -1;

    [ObservableProperty]
    public partial string NewEquipment { get; set; } = "";

    [ObservableProperty]
    public partial string Instructions { get; set; } = "";

    [ObservableProperty]
    public partial string Error { get; set; } = "";

    public bool IsOtherEquipment => EquipmentIndex >= 0 && EquipmentIndex < EquipmentOptions.Count && EquipmentOptions[EquipmentIndex] == OtherEquipment;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var id) && id is Guid g) _editId = g;
        if (query.TryGetValue("parentId", out var p) && p is Guid pg) _parentId = pg;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (Muscles.Count > 0) return; // ya cargado (volver de otra pantalla)

        var muscles = await muscleRepo.ListAsync();
        if (muscles.IsSuccess) foreach (var m in muscles.Value!.OrderBy(m => m.SortOrder)) Muscles.Add(m);
        var equipment = await exercises.ListEquipmentAsync();
        if (equipment.IsSuccess) foreach (var e in equipment.Value!) EquipmentOptions.Add(e);
        EquipmentOptions.Add(OtherEquipment);

        // Editar uno propio o partir de otro para crear una variante.
        var sourceId = _editId ?? _parentId;
        if (sourceId is null) return;
        var source = await exercises.GetAsync(sourceId.Value);
        if (!source.IsSuccess) { Error = source.Error!; return; }
        var s = source.Value!;

        if (_editId is not null)
        {
            _exercise = s;
            Title = "Editar ejercicio";
            Name = s.Name;
        }
        else
        {
            _exercise = new Exercise { IsCustom = true, ParentExerciseId = s.Id };
            Title = "Nueva variante";
            Name = s.Name + " (variante)";
        }
        TypeIndex = (int)s.Type switch { 0 => 0, 1 => 1, _ => 2 };
        EquipmentIndex = EquipmentOptions.IndexOf(s.Equipment);
        Instructions = s.Instructions;

        var links = await exercises.GetMusclesAsync(s.Id);
        if (!links.IsSuccess) return;
        foreach (var link in links.Value!)
        {
            var muscle = Muscles.FirstOrDefault(m => m.Id == link.Muscle.Id);
            if (muscle is null) continue;
            (link.Role == MuscleRole.Primary ? PrimarySelected : SecondarySelected).Add(muscle);
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var name = Name.Trim();
        if (name.Length == 0) { Error = "Ponle un nombre."; return; }
        var primary = PrimarySelected.Cast<MuscleGroup>().ToList();
        if (primary.Count == 0) { Error = "Elige al menos un músculo principal."; return; }

        var equipment = IsOtherEquipment ? NewEquipment.Trim()
            : EquipmentIndex >= 0 ? EquipmentOptions[EquipmentIndex] : "";

        _exercise.Name = name;
        _exercise.Type = TypeIndex switch { 1 => ExerciseType.Cardio, 2 => ExerciseType.BodyWeight, _ => ExerciseType.Strength };
        _exercise.Equipment = equipment;
        _exercise.BodyPart = primary[0].Name;
        _exercise.Instructions = Instructions.Trim();
        _exercise.IsCustom = true;

        var result = await exercises.SaveWithMusclesAsync(_exercise,
            primary.Select(m => m.Id), SecondarySelected.Cast<MuscleGroup>().Select(m => m.Id));
        if (!result.IsSuccess) { Error = result.Error!; return; }
        await Shell.Current.GoToAsync("..");
    }
}
