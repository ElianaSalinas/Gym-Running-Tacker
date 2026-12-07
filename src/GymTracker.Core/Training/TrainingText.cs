using GymTracker.Core.Entities;

namespace GymTracker.Core.Training;

public static class TrainingText
{
    public static string TypeName(ExerciseType type) => type switch
    {
        ExerciseType.Cardio => "Cardio",
        ExerciseType.BodyWeight => "Peso corporal",
        _ => "Fuerza",
    };

    /// <summary>"3 × 8–12 · 1:30" (series × repeticiones · descanso).</summary>
    public static string Target(RoutineExercise e)
    {
        var reps = e.TargetRepsMin == e.TargetRepsMax ? $"{e.TargetRepsMin}" : $"{e.TargetRepsMin}–{e.TargetRepsMax}";
        return $"{e.TargetSets} × {reps} · {Rest(e.RestSeconds)}";
    }

    public static string Rest(int seconds) => seconds < 60 ? $"{seconds} s" : $"{seconds / 60}:{seconds % 60:00}";

    public static readonly IReadOnlyList<string> WeekdayNames =
        ["Domingo", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado"];

    /// <summary>Valida las series objetivo. Devuelve el error o null.</summary>
    public static string? Validate(RoutineExercise e) =>
        e.TargetSets is < 1 or > 20 ? "Las series van de 1 a 20."
        : e.TargetRepsMin is < 1 or > 100 || e.TargetRepsMax is < 1 or > 100 ? "Las repeticiones van de 1 a 100."
        : e.TargetRepsMin > e.TargetRepsMax ? "El mínimo de repeticiones no puede ser mayor que el máximo."
        : e.RestSeconds is < 0 or > 900 ? "El descanso va de 0 a 15 minutos."
        : null;
}
