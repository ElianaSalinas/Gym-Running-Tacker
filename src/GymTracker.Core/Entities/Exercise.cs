namespace GymTracker.Core.Entities;

public enum ExerciseType { Strength = 0, Cardio = 1, BodyWeight = 2 }

public enum MuscleRole { Primary = 0, Secondary = 1 }

public enum BodyRegion { Upper = 0, Core = 1, Lower = 2 }

/// <summary>Grupo muscular (semilla fija, sección 12 del plan).</summary>
public class MuscleGroup : EntityBase
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public BodyRegion Region { get; set; }
    public int SortOrder { get; set; }
}

/// <summary>Ejercicio de la biblioteca: del catálogo o creado por la usuaria (RF-02).</summary>
public class Exercise : EntityBase
{
    public const string DatasetSource = "exercises-dataset";

    public string Name { get; set; } = "";
    public ExerciseType Type { get; set; }
    public string Equipment { get; set; } = "";
    /// <summary>Zona del cuerpo (Pecho, Espalda…), para filtrar.</summary>
    public string BodyPart { get; set; } = "";
    /// <summary>Pasos separados por salto de línea.</summary>
    public string Instructions { get; set; } = "";
    public string ImagePath { get; set; } = "";
    /// <summary>Si es una variante, el ejercicio del que deriva.</summary>
    public Guid? ParentExerciseId { get; set; }
    public bool IsCustom { get; set; }
    /// <summary>"exercises-dataset" para el catálogo; vacío en los propios.</summary>
    public string Source { get; set; } = "";
    public string SourceId { get; set; } = "";
}

/// <summary>Relación N:M ejercicio–músculo con su papel.</summary>
public class ExerciseMuscle : EntityBase
{
    public Guid ExerciseId { get; set; }
    public Guid MuscleGroupId { get; set; }
    public MuscleRole Role { get; set; }
}
