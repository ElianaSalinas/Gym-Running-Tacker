using GymTracker.Core.Body;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;
using SQLite;

namespace GymTracker.Data;

/// <summary>
/// Migraciones del esquema. La versión vive en PRAGMA user_version.
/// Nunca se edita una migración ya publicada: se añade una nueva al final.
/// CreateTable de sqlite-net crea la tabla o le añade las columnas nuevas de la clase,
/// así que una migración puede volver a llamarlo sobre una tabla existente.
/// </summary>
public static class Migrations
{
    public static readonly IReadOnlyList<(int Version, Action<SQLiteConnection> Apply)> All =
    [
        (1, db =>
        {
            db.CreateTable<UserProfile>(CreateFlags.ImplicitPK);
            db.CreateTable<ChangeLogEntry>(CreateFlags.ImplicitPK);
            db.Execute("CREATE INDEX IF NOT EXISTS ix_changelog_row ON ChangeLogEntry(RowId)");
        }),
        (2, db =>
        {
            // Unidades separadas para peso, altura y medidas. La v1 tenía una sola (UnitSystem).
            db.CreateTable<UserProfile>(CreateFlags.ImplicitPK);
            var hadUnitSystem = db.GetTableInfo(nameof(UserProfile)).Any(c => c.Name == "UnitSystem");
            db.Execute(hadUnitSystem
                ? "UPDATE UserProfile SET WeightUnit = UnitSystem, HeightUnit = UnitSystem, MeasureUnit = UnitSystem"
                : "UPDATE UserProfile SET WeightUnit = COALESCE(WeightUnit, 0), HeightUnit = COALESCE(HeightUnit, 0), MeasureUnit = COALESCE(MeasureUnit, 0)");

            db.CreateTable<MeasurementType>(CreateFlags.ImplicitPK);
            db.CreateTable<BodyMetric>(CreateFlags.ImplicitPK);
            db.Execute("CREATE INDEX IF NOT EXISTS ix_bodymetric_type_date ON BodyMetric(MeasurementTypeId, MeasuredAt)");

            foreach (var type in MeasurementCatalog.CreateSeed(DateTime.UtcNow))
                if (db.Find<MeasurementType>(type.Id) is null)
                    db.Insert(type);
        }),
        (3, db =>
        {
            // Módulo 3: biblioteca de ejercicios y rutinas.
            db.CreateTable<MuscleGroup>(CreateFlags.ImplicitPK);
            db.CreateTable<Exercise>(CreateFlags.ImplicitPK);
            db.CreateTable<ExerciseMuscle>(CreateFlags.ImplicitPK);
            db.CreateTable<Routine>(CreateFlags.ImplicitPK);
            db.CreateTable<RoutineDay>(CreateFlags.ImplicitPK);
            db.CreateTable<RoutineExercise>(CreateFlags.ImplicitPK);
            db.Execute("CREATE INDEX IF NOT EXISTS ix_exercise_name ON Exercise(Name COLLATE NOCASE)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_exercise_source ON Exercise(Source, SourceId)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_exercisemuscle_exercise ON ExerciseMuscle(ExerciseId)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_exercisemuscle_muscle ON ExerciseMuscle(MuscleGroupId)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_routineday_routine ON RoutineDay(RoutineId)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_routineexercise_day ON RoutineExercise(RoutineDayId)");

            foreach (var muscle in MuscleCatalog.CreateSeed(DateTime.UtcNow))
                if (db.Find<MuscleGroup>(muscle.Id) is null)
                    db.Insert(muscle);
        }),
        (4, db =>
        {
            // Módulo 4: sesiones de entrenamiento y series.
            db.CreateTable<WorkoutSession>(CreateFlags.ImplicitPK);
            db.CreateTable<SessionExercise>(CreateFlags.ImplicitPK);
            db.CreateTable<SetEntry>(CreateFlags.ImplicitPK);
            db.Execute("CREATE INDEX IF NOT EXISTS ix_workoutsession_status ON WorkoutSession(Status, StartedAt)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_sessionexercise_session ON SessionExercise(SessionId)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_sessionexercise_exercise ON SessionExercise(ExerciseId)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_setentry_exercise ON SetEntry(SessionExerciseId)");
        }),
        (5, db =>
        {
            // Módulo 5: nutrición y agua. UserProfile gana la unidad del agua y los botones rápidos.
            db.CreateTable<UserProfile>(CreateFlags.ImplicitPK);
            db.Execute("UPDATE UserProfile SET WaterUnit = COALESCE(WaterUnit, 0), WaterQuickMl = COALESCE(WaterQuickMl, ?)", "250,500,750");
            db.CreateTable<Food>(CreateFlags.ImplicitPK);
            db.CreateTable<FoodServing>(CreateFlags.ImplicitPK);
            db.CreateTable<FoodLog>(CreateFlags.ImplicitPK);
            db.CreateTable<WaterLog>(CreateFlags.ImplicitPK);
            db.CreateTable<NutritionGoal>(CreateFlags.ImplicitPK);
            db.Execute("CREATE INDEX IF NOT EXISTS ix_food_name ON Food(Name COLLATE NOCASE)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_food_source ON Food(Source, SourceId)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_food_barcode ON Food(Barcode)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_foodserving_food ON FoodServing(FoodId)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_foodlog_day ON FoodLog(Day)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_foodlog_food ON FoodLog(FoodId)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_waterlog_day ON WaterLog(Day)");
        }),
        (6, db =>
        {
            // Módulo 6: pasos. UserProfile gana objetivo de pasos y unidad de distancia.
            db.CreateTable<UserProfile>(CreateFlags.ImplicitPK);
            db.Execute("UPDATE UserProfile SET DistanceUnit = COALESCE(DistanceUnit, 0), StepGoal = COALESCE(StepGoal, 8000)");
            db.CreateTable<DailyActivity>(CreateFlags.ImplicitPK);
            db.Execute("CREATE UNIQUE INDEX IF NOT EXISTS ux_dailyactivity_day ON DailyActivity(Day)");
        }),
        (7, db =>
        {
            // Módulo 8: carreras con GPS.
            db.CreateTable<RunSession>(CreateFlags.ImplicitPK);
            db.CreateTable<RunPoint>(CreateFlags.ImplicitPK);
            db.Execute("CREATE INDEX IF NOT EXISTS ix_runsession_started ON RunSession(StartedAt)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_runpoint_run ON RunPoint(RunId, Seq)");
        }),
        (8, db =>
        {
            // Carreras en caminadora: tipo de carrera y tramos escritos a mano.
            db.CreateTable<RunSession>(CreateFlags.ImplicitPK);
            db.Execute("UPDATE RunSession SET Kind = COALESCE(Kind, 0)");
            db.CreateTable<RunInterval>(CreateFlags.ImplicitPK);
            db.Execute("CREATE INDEX IF NOT EXISTS ix_runinterval_run ON RunInterval(RunId, Seq)");
        }),
    ];

    public static int LatestVersion => All[^1].Version;

    /// <summary>Aplica en orden las migraciones pendientes, cada una en su transacción.</summary>
    public static void Apply(SQLiteConnection db)
    {
        var current = db.ExecuteScalar<int>("PRAGMA user_version");
        foreach (var (version, apply) in All)
        {
            if (version <= current) continue;
            db.RunInTransaction(() =>
            {
                apply(db);
                db.Execute($"PRAGMA user_version = {version}");
            });
        }
    }
}
