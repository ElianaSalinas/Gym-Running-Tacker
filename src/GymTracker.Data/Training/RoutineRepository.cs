using GymTracker.Core.Abstractions;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;
using SQLite;

namespace GymTracker.Data.Training;

public sealed class RoutineRepository(AppDatabase db, IClock clock)
    : SqliteRepository<Routine>(db, clock), IRoutineRepository
{
    private sealed class SummaryRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public bool Archived { get; set; }
        public int Days { get; set; }
        public int Exercises { get; set; }
    }

    private sealed class NameRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
    }

    public Task<Result<IReadOnlyList<RoutineSummary>>> ListSummariesAsync() =>
        Run<IReadOnlyList<RoutineSummary>>(async c =>
        {
            var rows = await c.QueryAsync<SummaryRow>("""
                SELECT r.Id, r.Name, r.Archived,
                  (SELECT COUNT(*) FROM RoutineDay d WHERE d.RoutineId = r.Id AND d.DeletedAt IS NULL) AS Days,
                  (SELECT COUNT(*) FROM RoutineExercise x JOIN RoutineDay d ON d.Id = x.RoutineDayId
                    WHERE d.RoutineId = r.Id AND d.DeletedAt IS NULL AND x.DeletedAt IS NULL) AS Exercises
                FROM Routine r WHERE r.DeletedAt IS NULL
                ORDER BY r.Archived, r.Name COLLATE NOCASE
                """);
            IReadOnlyList<RoutineSummary> list = rows.Select(r => new RoutineSummary(r.Id, r.Name, r.Days, r.Exercises, r.Archived)).ToList();
            return Result<IReadOnlyList<RoutineSummary>>.Ok(list);
        });

    public Task<Result<RoutineDetail>> GetDetailAsync(Guid routineId) =>
        Run(async c =>
        {
            var routine = await c.FindAsync<Routine>(routineId);
            if (routine is null || routine.IsDeleted) return Result<RoutineDetail>.Fail("La rutina no existe.");

            var days = await c.QueryAsync<RoutineDay>(
                "SELECT * FROM RoutineDay WHERE RoutineId = ? AND DeletedAt IS NULL ORDER BY SortOrder, CreatedAt", routineId);
            var items = await c.QueryAsync<RoutineExercise>("""
                SELECT x.* FROM RoutineExercise x JOIN RoutineDay d ON d.Id = x.RoutineDayId
                WHERE d.RoutineId = ? AND d.DeletedAt IS NULL AND x.DeletedAt IS NULL
                ORDER BY x.SortOrder, x.CreatedAt
                """, routineId);
            var names = (await c.QueryAsync<NameRow>("""
                SELECT e.Id, e.Name FROM Exercise e
                WHERE e.Id IN (SELECT x.ExerciseId FROM RoutineExercise x JOIN RoutineDay d ON d.Id = x.RoutineDayId WHERE d.RoutineId = ?)
                   OR e.Id IN (SELECT x.AlternativeExerciseId FROM RoutineExercise x JOIN RoutineDay d ON d.Id = x.RoutineDayId WHERE d.RoutineId = ?)
                """, routineId, routineId)).ToDictionary(n => n.Id, n => n.Name);

            string Name(Guid id) => names.TryGetValue(id, out var n) ? n : "(ejercicio borrado)";

            var detail = new RoutineDetail(routine, days.Select(d => new RoutineDayDetail(d,
                items.Where(i => i.RoutineDayId == d.Id)
                     .Select(i => new RoutineExerciseDetail(i, Name(i.ExerciseId),
                         i.AlternativeExerciseId is { } alt ? Name(alt) : null))
                     .ToList())).ToList());
            return Result<RoutineDetail>.Ok(detail);
        });

    public Task<Result<RoutineDay>> AddDayAsync(Guid routineId, string name) =>
        Run(async c =>
        {
            var day = new RoutineDay { RoutineId = routineId, Name = name };
            var now = _clock.UtcNow;
            await c.RunInTransactionAsync(conn =>
            {
                day.SortOrder = conn.ExecuteScalar<int>(
                    "SELECT COALESCE(MAX(SortOrder), -1) + 1 FROM RoutineDay WHERE RoutineId = ? AND DeletedAt IS NULL", routineId);
                Upsert(conn, day, now);
            });
            return Result<RoutineDay>.Ok(day);
        });

    public Task<Result<RoutineExercise>> AddExerciseAsync(Guid dayId, Guid exerciseId) =>
        Run(async c =>
        {
            var item = new RoutineExercise { RoutineDayId = dayId, ExerciseId = exerciseId };
            var now = _clock.UtcNow;
            await c.RunInTransactionAsync(conn =>
            {
                var exercise = conn.Find<Exercise>(exerciseId);
                if (exercise?.Type == ExerciseType.Cardio)
                {
                    // Cardio: 1 serie larga por defecto.
                    item.TargetSets = 1; item.TargetRepsMin = 1; item.TargetRepsMax = 1; item.RestSeconds = 0;
                }
                item.SortOrder = conn.ExecuteScalar<int>(
                    "SELECT COALESCE(MAX(SortOrder), -1) + 1 FROM RoutineExercise WHERE RoutineDayId = ? AND DeletedAt IS NULL", dayId);
                Upsert(conn, item, now);
            });
            return Result<RoutineExercise>.Ok(item);
        });

    public Task<Result> ReorderDaysAsync(Guid routineId, IReadOnlyList<Guid> orderedDayIds) =>
        Reorder<RoutineDay>(orderedDayIds, d => d.RoutineId == routineId, (d, i) => d.SortOrder = i);

    public Task<Result> ReorderExercisesAsync(Guid dayId, IReadOnlyList<Guid> orderedIds) =>
        Reorder<RoutineExercise>(orderedIds, x => x.RoutineDayId == dayId, (x, i) => x.SortOrder = i);

    private Task<Result> Reorder<TRow>(IReadOnlyList<Guid> ids, Func<TRow, bool> belongs, Action<TRow, int> setOrder)
        where TRow : EntityBase, new() =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var ok = true;
            await c.RunInTransactionAsync(conn =>
            {
                for (var i = 0; i < ids.Count; i++)
                {
                    var row = conn.Find<TRow>(ids[i]);
                    if (row is null || !belongs(row)) { ok = false; throw new InvalidOperationException("Elemento ajeno a la lista."); }
                    setOrder(row, i);
                    Upsert(conn, row, now);
                }
            });
            return ok ? Result.Ok() : Result.Fail("No se pudo reordenar.");
        });

    public Task<Result<Routine>> DuplicateAsync(Guid routineId, string newName) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            Routine? copy = null;
            await c.RunInTransactionAsync(conn =>
            {
                var source = conn.Find<Routine>(routineId) ?? throw new InvalidOperationException("La rutina no existe.");
                copy = new Routine { Name = newName, Notes = source.Notes };
                Upsert(conn, copy, now);

                foreach (var day in conn.Query<RoutineDay>("SELECT * FROM RoutineDay WHERE RoutineId = ? AND DeletedAt IS NULL", routineId))
                {
                    var newDay = new RoutineDay { RoutineId = copy.Id, Name = day.Name, Weekday = day.Weekday, SortOrder = day.SortOrder };
                    Upsert(conn, newDay, now);
                    foreach (var x in conn.Query<RoutineExercise>("SELECT * FROM RoutineExercise WHERE RoutineDayId = ? AND DeletedAt IS NULL", day.Id))
                        Upsert(conn, new RoutineExercise
                        {
                            RoutineDayId = newDay.Id,
                            ExerciseId = x.ExerciseId,
                            SortOrder = x.SortOrder,
                            TargetSets = x.TargetSets,
                            TargetRepsMin = x.TargetRepsMin,
                            TargetRepsMax = x.TargetRepsMax,
                            RestSeconds = x.RestSeconds,
                            AlternativeExerciseId = x.AlternativeExerciseId,
                            Notes = x.Notes,
                        }, now);
                }
            });
            return Result<Routine>.Ok(copy!);
        });

    public override Task<Result> DeleteAsync(Guid id) => Cascade(id, deleted: true);

    public override Task<Result> RestoreAsync(Guid id) => Cascade(id, deleted: false);

    public Task<Result> DeleteDayCascadeAsync(Guid dayId) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var found = false;
            await c.RunInTransactionAsync(conn =>
            {
                found = MarkDeleted<RoutineDay>(conn, dayId, deleted: true, now);
                foreach (var x in conn.Query<RoutineExercise>("SELECT * FROM RoutineExercise WHERE RoutineDayId = ? AND DeletedAt IS NULL", dayId))
                    MarkDeleted<RoutineExercise>(conn, x.Id, deleted: true, now);
            });
            return found ? Result.Ok() : Result.Fail("El día no existe.");
        });

    /// <summary>
    /// Borra la rutina con sus días y ejercicios. Al restaurar, vuelven solo los hijos que se borraron
    /// en ese mismo momento (no los que ya estaban en la papelera antes).
    /// </summary>
    private Task<Result> Cascade(Guid routineId, bool deleted) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var found = false;
            await c.RunInTransactionAsync(conn =>
            {
                var routine = conn.Find<Routine>(routineId);
                if (routine is null) return;
                found = true;
                var deletedAt = routine.DeletedAt;

                bool Affected(EntityBase child) => deleted ? child.DeletedAt is null : child.DeletedAt == deletedAt;

                foreach (var day in conn.Query<RoutineDay>("SELECT * FROM RoutineDay WHERE RoutineId = ?", routineId))
                {
                    foreach (var x in conn.Query<RoutineExercise>("SELECT * FROM RoutineExercise WHERE RoutineDayId = ?", day.Id))
                        if (Affected(x)) MarkDeleted<RoutineExercise>(conn, x.Id, deleted, now);
                    if (Affected(day)) MarkDeleted<RoutineDay>(conn, day.Id, deleted, now);
                }
                MarkDeleted<Routine>(conn, routineId, deleted, now);
            });
            return found ? Result.Ok() : Result.Fail("La rutina no existe.");
        });
}
