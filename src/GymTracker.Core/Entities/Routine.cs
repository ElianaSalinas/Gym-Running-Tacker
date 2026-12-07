namespace GymTracker.Core.Entities;

/// <summary>Rutina: un conjunto de días de entrenamiento (RF-04).</summary>
public class Routine : EntityBase
{
    public string Name { get; set; } = "";
    public string Notes { get; set; } = "";
    public bool Archived { get; set; }
}

/// <summary>Un día de la rutina ("Pierna", "Empuje"…), opcionalmente fijado a un día de la semana.</summary>
public class RoutineDay : EntityBase
{
    public Guid RoutineId { get; set; }
    public string Name { get; set; } = "";
    /// <summary>0 = domingo … 6 = sábado (DayOfWeek); null si no tiene día fijo.</summary>
    public int? Weekday { get; set; }
    public int SortOrder { get; set; }
}

/// <summary>Ejercicio dentro de un día, con sus series objetivo.</summary>
public class RoutineExercise : EntityBase
{
    public Guid RoutineDayId { get; set; }
    public Guid ExerciseId { get; set; }
    public int SortOrder { get; set; }
    public int TargetSets { get; set; } = 3;
    public int TargetRepsMin { get; set; } = 8;
    public int TargetRepsMax { get; set; } = 12;
    public int RestSeconds { get; set; } = 90;
    /// <summary>Ejercicio alternativo sugerido si la máquina está ocupada (HU-B5).</summary>
    public Guid? AlternativeExerciseId { get; set; }
    public string Notes { get; set; } = "";
}
