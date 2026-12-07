using GymTracker.Core.Entities;

namespace GymTracker.Data;

/// <summary>
/// Todas las tablas de la app. La exportación, la importación y la papelera
/// recorren esta lista: al añadir una entidad nueva, se agrega aquí
/// y se crea en una migración nueva en <see cref="Migrations"/>.
/// El orden importa al importar: primero las tablas a las que otras hacen referencia.
/// </summary>
public static class EntityRegistry
{
    public static readonly IReadOnlyList<Type> All =
    [
        typeof(UserProfile),
        typeof(MeasurementType),
        typeof(BodyMetric),
        typeof(MuscleGroup),
        typeof(Exercise),
        typeof(ExerciseMuscle),
        typeof(Routine),
        typeof(RoutineDay),
        typeof(RoutineExercise),
        typeof(WorkoutSession),
        typeof(SessionExercise),
        typeof(SetEntry),
        typeof(Food),
        typeof(FoodServing),
        typeof(FoodLog),
        typeof(WaterLog),
        typeof(NutritionGoal),
        typeof(DailyActivity),
        typeof(RunSession),
        typeof(RunPoint),
        typeof(RunInterval),
        typeof(ChangeLogEntry),
    ];
}
