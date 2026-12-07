using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;

namespace GymTracker.App.Features.Workout.ViewModels;

public sealed record InstructionStep(int Number, string Text);

/// <summary>Ficha de un ejercicio: músculos, equipo e instrucciones.</summary>
public partial class ExerciseDetailViewModel(IExerciseRepository exercises) : ObservableObject, IQueryAttributable
{
    private Guid _id;

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Info { get; set; } = "";

    [ObservableProperty]
    public partial string Primary { get; set; } = "";

    [ObservableProperty]
    public partial string Secondary { get; set; } = "";

    [ObservableProperty]
    public partial string Parent { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<InstructionStep> Steps { get; set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditCommand), nameof(DeleteCommand))]
    public partial bool IsCustom { get; set; }

    [ObservableProperty]
    public partial bool HasSteps { get; set; }

    /// <summary>Id del catálogo para la animación (la del original si es una variante). Vacío si no hay.</summary>
    [ObservableProperty]
    public partial string MediaId { get; set; } = "";

    public string Attribution => GymTracker.App.Services.ExerciseMedia.Attribution;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var id) && id is Guid g) _id = g;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var result = await exercises.GetAsync(_id);
        if (!result.IsSuccess) { Name = result.Error!; return; }
        var e = result.Value!;
        Name = e.Name;
        IsCustom = e.IsCustom;
        Info = string.Join(" · ", new[] { TrainingText.TypeName(e.Type), e.Equipment, e.BodyPart }.Where(s => s.Length > 0));

        var muscles = await exercises.GetMusclesAsync(_id);
        var list = muscles.IsSuccess ? muscles.Value! : [];
        Primary = string.Join(", ", list.Where(m => m.Role == MuscleRole.Primary).Select(m => m.Muscle.Name));
        Secondary = string.Join(", ", list.Where(m => m.Role == MuscleRole.Secondary).Select(m => m.Muscle.Name));

        var parent = e.ParentExerciseId is { } parentId && (await exercises.GetAsync(parentId)) is { IsSuccess: true } p ? p.Value : null;
        Parent = parent is not null ? $"Variante de {parent.Name}" : "";
        MediaId = e.Source == Exercise.DatasetSource ? e.SourceId
            : parent?.Source == Exercise.DatasetSource ? parent.SourceId
            : "";

        Steps = e.Instructions.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select((s, i) => new InstructionStep(i + 1, s)).ToList();
        HasSteps = Steps.Count > 0;
    }

    [RelayCommand(CanExecute = nameof(IsCustom))]
    private Task EditAsync() =>
        Shell.Current.GoToAsync("exerciseedit", new Dictionary<string, object> { ["id"] = _id });

    [RelayCommand]
    private Task VariantAsync() =>
        Shell.Current.GoToAsync("exerciseedit", new Dictionary<string, object> { ["parentId"] = _id });

    [RelayCommand(CanExecute = nameof(IsCustom))]
    private async Task DeleteAsync()
    {
        if (!IsCustom) return;
        var ok = await Shell.Current.DisplayAlertAsync("Borrar ejercicio",
            $"¿Borrar «{Name}»? Las rutinas que lo usan lo mostrarán como borrado. Se guarda 30 días en la papelera.",
            "Borrar", "Cancelar");
        if (!ok) return;
        await exercises.DeleteAsync(_id);
        await Shell.Current.GoToAsync("..");
    }
}
