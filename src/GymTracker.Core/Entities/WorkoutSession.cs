namespace GymTracker.Core.Entities;

public enum SessionStatus { Active = 0, Finished = 1 }

public enum SetKind { Working = 0, Warmup = 1, Drop = 2 }

/// <summary>Un entrenamiento. Solo puede haber una sesión activa a la vez; sobrevive a cierres de la app.</summary>
public class WorkoutSession : EntityBase
{
    /// <summary>Día de rutina del que salió; null en un entreno libre.</summary>
    public Guid? RoutineDayId { get; set; }
    public string Name { get; set; } = "";
    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public SessionStatus Status { get; set; }
    public string Notes { get; set; } = "";
    /// <summary>Fin del descanso en curso (UTC), para recuperarlo si la app se cierra.</summary>
    public DateTime? RestEndsAt { get; set; }
}

/// <summary>Ejercicio dentro de una sesión, con el objetivo copiado de la rutina al empezar.</summary>
public class SessionExercise : EntityBase
{
    public Guid SessionId { get; set; }
    public Guid ExerciseId { get; set; }
    public int SortOrder { get; set; }
    /// <summary>Si se cambió por una alternativa, el ejercicio original (HU-B5).</summary>
    public Guid? ReplacedExerciseId { get; set; }
    public int TargetSets { get; set; }
    public int TargetRepsMin { get; set; }
    public int TargetRepsMax { get; set; }
    public int RestSeconds { get; set; } = 90;
    public string Notes { get; set; } = "";
}

/// <summary>Una serie. Se guarda al tocarla (RNF-02); CompletedAt marca que se hizo.</summary>
public class SetEntry : EntityBase
{
    public Guid SessionExerciseId { get; set; }
    public int SetIndex { get; set; }
    public SetKind Kind { get; set; }
    public double? WeightKg { get; set; }
    public int? Reps { get; set; }
    /// <summary>Repeticiones en reserva (0–5).</summary>
    public int? Rir { get; set; }
    /// <summary>Esfuerzo percibido (6–10).</summary>
    public double? Rpe { get; set; }
    public int RestSeconds { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string Note { get; set; } = "";

    public bool IsDone => CompletedAt is not null;
}
