using GymTracker.Core.Common;
using GymTracker.Core.Entities;

namespace GymTracker.Core.Abstractions;

public sealed record ExerciseFilter(
    string? Text = null,
    Guid? MuscleGroupId = null,
    string? Equipment = null,
    ExerciseType? Type = null,
    bool OnlyCustom = false,
    int Limit = 2000);

/// <summary>Fila de la biblioteca: lo justo para la lista.</summary>
/// <param name="MediaId">Id del catálogo para su animación (el propio, o el del ejercicio del que deriva una variante). Vacío si no tiene.</param>
public sealed record ExerciseSummary(Guid Id, string Name, ExerciseType Type, string Equipment, string PrimaryMuscles, bool IsCustom, string MediaId = "");

public sealed record ExerciseMuscleInfo(MuscleGroup Muscle, MuscleRole Role);

public interface IExerciseRepository : IRepository<Exercise>
{
    Task<Result<IReadOnlyList<ExerciseSummary>>> SearchAsync(ExerciseFilter filter);
    Task<Result<IReadOnlyList<ExerciseMuscleInfo>>> GetMusclesAsync(Guid exerciseId);
    Task<Result<IReadOnlyList<string>>> ListEquipmentAsync();
    /// <summary>Guarda el ejercicio y reemplaza sus músculos en una sola transacción.</summary>
    Task<Result<Exercise>> SaveWithMusclesAsync(Exercise exercise, IEnumerable<Guid> primary, IEnumerable<Guid> secondary);
    Task<Result<int>> CountAsync();
}

public sealed record RoutineExerciseDetail(RoutineExercise Item, string ExerciseName, string? AlternativeName);

public sealed record RoutineDayDetail(RoutineDay Day, IReadOnlyList<RoutineExerciseDetail> Exercises);

public sealed record RoutineDetail(Routine Routine, IReadOnlyList<RoutineDayDetail> Days);

public sealed record RoutineSummary(Guid Id, string Name, int Days, int Exercises, bool Archived);

public interface IRoutineRepository : IRepository<Routine>
{
    Task<Result<IReadOnlyList<RoutineSummary>>> ListSummariesAsync();
    Task<Result<RoutineDetail>> GetDetailAsync(Guid routineId);
    Task<Result<RoutineDay>> AddDayAsync(Guid routineId, string name);
    Task<Result<RoutineExercise>> AddExerciseAsync(Guid dayId, Guid exerciseId);
    /// <summary>Guarda el nuevo orden: el índice en la lista pasa a ser SortOrder.</summary>
    Task<Result> ReorderDaysAsync(Guid routineId, IReadOnlyList<Guid> orderedDayIds);
    Task<Result> ReorderExercisesAsync(Guid dayId, IReadOnlyList<Guid> orderedIds);
    /// <summary>Copia completa (días y ejercicios) con un nombre nuevo (HU-B4).</summary>
    Task<Result<Routine>> DuplicateAsync(Guid routineId, string newName);
    // DeleteAsync/RestoreAsync de una rutina incluyen sus días y ejercicios (cascada).
    Task<Result> DeleteDayCascadeAsync(Guid dayId);
}
