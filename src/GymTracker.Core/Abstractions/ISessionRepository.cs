using GymTracker.Core.Common;
using GymTracker.Core.Entities;

namespace GymTracker.Core.Abstractions;

public sealed record SessionExerciseDetail(
    SessionExercise Item,
    string ExerciseName,
    string? ReplacedName,
    Guid? AlternativeExerciseId,
    IReadOnlyList<SetEntry> Sets,
    /// <summary>Series hechas de este ejercicio en la última sesión terminada (HU-B1).</summary>
    IReadOnlyList<SetEntry> Previous);

public sealed record SessionDetail(WorkoutSession Session, IReadOnlyList<SessionExerciseDetail> Exercises);

public sealed record SessionSummary(Guid Id, string Name, DateTime StartedAt, TimeSpan Duration, int SetsDone, double VolumeKg);

public interface ISessionRepository : IRepository<WorkoutSession>
{
    Task<Result<WorkoutSession?>> GetActiveAsync();
    /// <summary>Empieza una sesión copiando los ejercicios y series objetivo del día (o vacía si dayId es null).</summary>
    Task<Result<WorkoutSession>> StartAsync(Guid? routineDayId, string name);
    Task<Result<SessionDetail>> GetDetailAsync(Guid sessionId);
    Task<Result<SessionExercise>> AddExerciseAsync(Guid sessionId, Guid exerciseId);
    /// <summary>Cambia el ejercicio por otro conservando el vínculo al original.</summary>
    Task<Result> ReplaceExerciseAsync(Guid sessionExerciseId, Guid newExerciseId);
    Task<Result> RemoveExerciseAsync(Guid sessionExerciseId);
    /// <summary>Añade una serie copiando los valores de la última.</summary>
    Task<Result<SetEntry>> AddSetAsync(Guid sessionExerciseId);
    Task<Result<SetEntry>> SaveSetAsync(SetEntry set);
    Task<Result> DeleteSetAsync(Guid setId);
    Task<Result> SetRestEndAsync(Guid sessionId, DateTime? restEndsAtUtc);
    /// <summary>Termina: borra las series sin hacer y guarda la hora de fin.</summary>
    Task<Result<SessionSummary>> FinishAsync(Guid sessionId, string notes);
    /// <summary>Descarta la sesión entera (a la papelera).</summary>
    Task<Result> DiscardAsync(Guid sessionId);
    Task<Result<IReadOnlyList<SessionSummary>>> ListHistoryAsync(int limit = 100);
    /// <summary>Sesiones terminadas desde una fecha, de la más antigua a la más reciente (gráficos).</summary>
    Task<Result<IReadOnlyList<SessionSummary>>> ListFinishedSinceAsync(DateTime sinceUtc);
}
