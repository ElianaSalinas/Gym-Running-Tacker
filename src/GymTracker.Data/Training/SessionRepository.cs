using GymTracker.Core.Abstractions;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;
using SQLite;

namespace GymTracker.Data.Training;

/// <summary>
/// Sesiones de entrenamiento. Cada toque se guarda al momento (RNF-02): si la app se cierra,
/// la sesión activa sigue en la BD y se retoma.
/// </summary>
public sealed class SessionRepository(AppDatabase db, IClock clock)
    : SqliteRepository<WorkoutSession>(db, clock), ISessionRepository
{
    private const int Finished = (int)SessionStatus.Finished;
    private const int Active = (int)SessionStatus.Active;

    private sealed class NameRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
    }

    private sealed class SummaryRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public DateTime StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public int SetsDone { get; set; }
        public double VolumeKg { get; set; }
    }

    public Task<Result<WorkoutSession?>> GetActiveAsync() =>
        Run<WorkoutSession?>(async c =>
        {
            var rows = await c.QueryAsync<WorkoutSession>(
                "SELECT * FROM WorkoutSession WHERE Status = ? AND DeletedAt IS NULL ORDER BY StartedAt DESC LIMIT 1", Active);
            return Result<WorkoutSession?>.Ok(rows.FirstOrDefault());
        });

    public Task<Result<WorkoutSession>> StartAsync(Guid? routineDayId, string name) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            WorkoutSession? session = null;
            string? error = null;
            await c.RunInTransactionAsync(conn =>
            {
                if (conn.ExecuteScalar<int>("SELECT COUNT(*) FROM WorkoutSession WHERE Status = ? AND DeletedAt IS NULL", Active) > 0)
                {
                    error = "Ya hay un entrenamiento en curso. Termínalo o descártalo antes de empezar otro.";
                    return;
                }

                session = new WorkoutSession { RoutineDayId = routineDayId, Name = name, StartedAt = now, Status = SessionStatus.Active };
                Upsert(conn, session, now);
                if (routineDayId is null) return;

                var items = conn.Query<RoutineExercise>(
                    "SELECT * FROM RoutineExercise WHERE RoutineDayId = ? AND DeletedAt IS NULL ORDER BY SortOrder, CreatedAt", routineDayId);
                for (var i = 0; i < items.Count; i++)
                {
                    var x = items[i];
                    var item = new SessionExercise
                    {
                        SessionId = session.Id,
                        ExerciseId = x.ExerciseId,
                        SortOrder = i,
                        TargetSets = x.TargetSets,
                        TargetRepsMin = x.TargetRepsMin,
                        TargetRepsMax = x.TargetRepsMax,
                        RestSeconds = x.RestSeconds,
                        Notes = x.Notes,
                    };
                    Upsert(conn, item, now);
                    CreatePlannedSets(conn, item, now);
                }
            });
            return error is not null ? Result<WorkoutSession>.Fail(error) : Result<WorkoutSession>.Ok(session!);
        });

    public Task<Result<SessionDetail>> GetDetailAsync(Guid sessionId) =>
        Run(async c =>
        {
            SessionDetail? detail = null;
            await c.RunInTransactionAsync(conn =>
            {
                var session = conn.Find<WorkoutSession>(sessionId);
                if (session is null || session.IsDeleted) return;

                var items = conn.Query<SessionExercise>(
                    "SELECT * FROM SessionExercise WHERE SessionId = ? AND DeletedAt IS NULL ORDER BY SortOrder, CreatedAt", sessionId);
                var sets = conn.Query<SetEntry>("""
                    SELECT s.* FROM SetEntry s JOIN SessionExercise x ON x.Id = s.SessionExerciseId
                    WHERE x.SessionId = ? AND s.DeletedAt IS NULL ORDER BY s.SetIndex
                    """, sessionId);
                var names = conn.Query<NameRow>("""
                    SELECT e.Id, e.Name FROM Exercise e
                    WHERE e.Id IN (SELECT ExerciseId FROM SessionExercise WHERE SessionId = ?)
                       OR e.Id IN (SELECT ReplacedExerciseId FROM SessionExercise WHERE SessionId = ?)
                    """, sessionId, sessionId).ToDictionary(n => n.Id, n => n.Name);
                var plan = session.RoutineDayId is { } dayId
                    ? conn.Query<RoutineExercise>("SELECT * FROM RoutineExercise WHERE RoutineDayId = ? AND DeletedAt IS NULL", dayId)
                    : [];

                string Name(Guid id) => names.TryGetValue(id, out var n) ? n : "(ejercicio borrado)";

                var exercises = items.Select(x =>
                {
                    var original = x.ReplacedExerciseId ?? x.ExerciseId;
                    var alternative = plan.FirstOrDefault(p => p.ExerciseId == original)?.AlternativeExerciseId;
                    return new SessionExerciseDetail(
                        x,
                        Name(x.ExerciseId),
                        x.ReplacedExerciseId is { } r ? Name(r) : null,
                        alternative,
                        sets.Where(s => s.SessionExerciseId == x.Id).ToList(),
                        PreviousSets(conn, x.ExerciseId, sessionId));
                }).ToList();
                detail = new SessionDetail(session, exercises);
            });
            return detail is null ? Result<SessionDetail>.Fail("La sesión no existe.") : Result<SessionDetail>.Ok(detail);
        });

    public Task<Result<SessionExercise>> AddExerciseAsync(Guid sessionId, Guid exerciseId) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var item = new SessionExercise { SessionId = sessionId, ExerciseId = exerciseId, TargetSets = 3, TargetRepsMin = 8, TargetRepsMax = 12 };
            await c.RunInTransactionAsync(conn =>
            {
                if (conn.Find<Exercise>(exerciseId)?.Type == ExerciseType.Cardio)
                {
                    item.TargetSets = 1; item.TargetRepsMin = 1; item.TargetRepsMax = 1; item.RestSeconds = 0;
                }
                item.SortOrder = conn.ExecuteScalar<int>(
                    "SELECT COALESCE(MAX(SortOrder), -1) + 1 FROM SessionExercise WHERE SessionId = ? AND DeletedAt IS NULL", sessionId);
                Upsert(conn, item, now);
                CreatePlannedSets(conn, item, now);
            });
            return Result<SessionExercise>.Ok(item);
        });

    public Task<Result> ReplaceExerciseAsync(Guid sessionExerciseId, Guid newExerciseId) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var found = false;
            await c.RunInTransactionAsync(conn =>
            {
                var item = conn.Find<SessionExercise>(sessionExerciseId);
                if (item is null || item.IsDeleted) return;
                found = true;
                if (item.ExerciseId == newExerciseId) return;

                var original = item.ReplacedExerciseId ?? item.ExerciseId;
                item.ReplacedExerciseId = original == newExerciseId ? null : original;
                item.ExerciseId = newExerciseId;
                Upsert(conn, item, now);

                // Las series sin hacer se rellenan con las marcas del ejercicio nuevo.
                var previous = PreviousSets(conn, newExerciseId, item.SessionId);
                foreach (var set in LiveSets(conn, item.Id).Where(s => !s.IsDone))
                {
                    Prefill(set, previous, item);
                    Upsert(conn, set, now);
                }
            });
            return found ? Result.Ok() : Result.Fail("El ejercicio no está en la sesión.");
        });

    public Task<Result> RemoveExerciseAsync(Guid sessionExerciseId) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var found = false;
            await c.RunInTransactionAsync(conn =>
            {
                found = MarkDeleted<SessionExercise>(conn, sessionExerciseId, deleted: true, now);
                foreach (var set in LiveSets(conn, sessionExerciseId))
                    MarkDeleted<SetEntry>(conn, set.Id, deleted: true, now);
            });
            return found ? Result.Ok() : Result.Fail("El ejercicio no está en la sesión.");
        });

    public Task<Result<SetEntry>> AddSetAsync(Guid sessionExerciseId) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            SetEntry? set = null;
            await c.RunInTransactionAsync(conn =>
            {
                var item = conn.Find<SessionExercise>(sessionExerciseId);
                if (item is null || item.IsDeleted) return;
                var sets = LiveSets(conn, sessionExerciseId);
                var last = sets.LastOrDefault();
                set = new SetEntry
                {
                    SessionExerciseId = sessionExerciseId,
                    SetIndex = sets.Count,
                    RestSeconds = item.RestSeconds,
                };
                if (last is not null)
                {
                    set.Kind = last.Kind == SetKind.Warmup ? SetKind.Working : last.Kind;
                    set.WeightKg = last.WeightKg;
                    set.Reps = last.Reps;
                }
                else
                {
                    Prefill(set, PreviousSets(conn, item.ExerciseId, item.SessionId), item);
                }
                Upsert(conn, set, now);
            });
            return set is null ? Result<SetEntry>.Fail("El ejercicio no está en la sesión.") : Result<SetEntry>.Ok(set);
        });

    public Task<Result<SetEntry>> SaveSetAsync(SetEntry set) =>
        Run(async c =>
        {
            if (SessionCalculations.Validate(set) is { } error) return Result<SetEntry>.Fail(error);
            var now = _clock.UtcNow;
            await c.RunInTransactionAsync(conn => Upsert(conn, set, now));
            return Result<SetEntry>.Ok(set);
        });

    public Task<Result> DeleteSetAsync(Guid setId) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var found = false;
            await c.RunInTransactionAsync(conn =>
            {
                var set = conn.Find<SetEntry>(setId);
                if (set is null || set.IsDeleted) return;
                found = true;
                MarkDeleted<SetEntry>(conn, setId, deleted: true, now);

                // Renumera las que quedan: 0, 1, 2…
                var rest = LiveSets(conn, set.SessionExerciseId);
                for (var i = 0; i < rest.Count; i++)
                    if (rest[i].SetIndex != i)
                    {
                        rest[i].SetIndex = i;
                        Upsert(conn, rest[i], now);
                    }
            });
            return found ? Result.Ok() : Result.Fail("La serie no existe.");
        });

    public Task<Result> SetRestEndAsync(Guid sessionId, DateTime? restEndsAtUtc) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var found = false;
            await c.RunInTransactionAsync(conn =>
            {
                var session = conn.Find<WorkoutSession>(sessionId);
                if (session is null) return;
                found = true;
                session.RestEndsAt = restEndsAtUtc;
                Upsert(conn, session, now);
            });
            return found ? Result.Ok() : Result.Fail("La sesión no existe.");
        });

    public Task<Result<SessionSummary>> FinishAsync(Guid sessionId, string notes) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            SessionSummary? summary = null;
            await c.RunInTransactionAsync(conn =>
            {
                var session = conn.Find<WorkoutSession>(sessionId);
                if (session is null || session.IsDeleted || session.Status != SessionStatus.Active) return;

                // Lo que no se hizo no cuenta: series sin marcar y ejercicios sin ninguna serie hecha.
                foreach (var item in conn.Query<SessionExercise>("SELECT * FROM SessionExercise WHERE SessionId = ? AND DeletedAt IS NULL", sessionId))
                {
                    var sets = LiveSets(conn, item.Id);
                    foreach (var set in sets.Where(s => !s.IsDone))
                        MarkDeleted<SetEntry>(conn, set.Id, deleted: true, now);
                    if (!sets.Any(s => s.IsDone))
                        MarkDeleted<SessionExercise>(conn, item.Id, deleted: true, now);
                }

                session.Status = SessionStatus.Finished;
                session.EndedAt = now;
                session.Notes = notes;
                session.RestEndsAt = null;
                Upsert(conn, session, now);
                summary = Summaries(conn, "w.Id = ?", sessionId).Single();
            });
            return summary is null ? Result<SessionSummary>.Fail("No hay una sesión activa con ese id.") : Result<SessionSummary>.Ok(summary);
        });

    public Task<Result> DiscardAsync(Guid sessionId) => DeleteAsync(sessionId);

    public Task<Result<IReadOnlyList<SessionSummary>>> ListHistoryAsync(int limit = 100) =>
        Run<IReadOnlyList<SessionSummary>>(async c =>
        {
            IReadOnlyList<SessionSummary> list = [];
            await c.RunInTransactionAsync(conn =>
                list = Summaries(conn, "w.Status = ? AND w.DeletedAt IS NULL ORDER BY w.StartedAt DESC LIMIT ?", Finished, limit));
            return Result<IReadOnlyList<SessionSummary>>.Ok(list);
        });

    public Task<Result<IReadOnlyList<SessionSummary>>> ListFinishedSinceAsync(DateTime sinceUtc) =>
        Run<IReadOnlyList<SessionSummary>>(async c =>
        {
            IReadOnlyList<SessionSummary> list = [];
            await c.RunInTransactionAsync(conn =>
                list = Summaries(conn, "w.Status = ? AND w.DeletedAt IS NULL AND w.StartedAt >= ? ORDER BY w.StartedAt", Finished, sinceUtc));
            return Result<IReadOnlyList<SessionSummary>>.Ok(list);
        });

    public override Task<Result> DeleteAsync(Guid id) => Cascade(id, deleted: true);

    public override Task<Result> RestoreAsync(Guid id) => Cascade(id, deleted: false);

    /// <summary>Borra o restaura la sesión con sus ejercicios y series (solo los borrados a la vez que ella).</summary>
    private Task<Result> Cascade(Guid sessionId, bool deleted) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var found = false;
            await c.RunInTransactionAsync(conn =>
            {
                var session = conn.Find<WorkoutSession>(sessionId);
                if (session is null) return;
                found = true;
                var deletedAt = session.DeletedAt;
                bool Affected(EntityBase child) => deleted ? child.DeletedAt is null : child.DeletedAt == deletedAt;

                foreach (var item in conn.Query<SessionExercise>("SELECT * FROM SessionExercise WHERE SessionId = ?", sessionId))
                {
                    foreach (var set in conn.Query<SetEntry>("SELECT * FROM SetEntry WHERE SessionExerciseId = ?", item.Id))
                        if (Affected(set)) MarkDeleted<SetEntry>(conn, set.Id, deleted, now);
                    if (Affected(item)) MarkDeleted<SessionExercise>(conn, item.Id, deleted, now);
                }
                MarkDeleted<WorkoutSession>(conn, sessionId, deleted, now);
            });
            return found ? Result.Ok() : Result.Fail("La sesión no existe.");
        });

    private static List<SetEntry> LiveSets(SQLiteConnection conn, Guid sessionExerciseId) =>
        conn.Query<SetEntry>("SELECT * FROM SetEntry WHERE SessionExerciseId = ? AND DeletedAt IS NULL ORDER BY SetIndex, CreatedAt", sessionExerciseId);

    /// <summary>Series hechas del ejercicio en la sesión terminada más reciente que lo tenga (HU-B1).</summary>
    private static List<SetEntry> PreviousSets(SQLiteConnection conn, Guid exerciseId, Guid excludeSessionId)
    {
        var lastItem = conn.Query<SessionExercise>("""
            SELECT x.* FROM SessionExercise x JOIN WorkoutSession w ON w.Id = x.SessionId
            WHERE x.ExerciseId = ? AND w.Status = ? AND w.Id <> ? AND w.DeletedAt IS NULL AND x.DeletedAt IS NULL
              AND EXISTS (SELECT 1 FROM SetEntry s WHERE s.SessionExerciseId = x.Id AND s.DeletedAt IS NULL AND s.CompletedAt IS NOT NULL)
            ORDER BY w.StartedAt DESC, x.SortOrder LIMIT 1
            """, exerciseId, Finished, excludeSessionId).FirstOrDefault();
        return lastItem is null
            ? []
            : conn.Query<SetEntry>(
                "SELECT * FROM SetEntry WHERE SessionExerciseId = ? AND DeletedAt IS NULL AND CompletedAt IS NOT NULL ORDER BY SetIndex",
                lastItem.Id);
    }

    /// <summary>Crea las series objetivo, rellenas con lo de la última vez (o las repeticiones mínimas).</summary>
    private static void CreatePlannedSets(SQLiteConnection conn, SessionExercise item, DateTime now)
    {
        var previous = PreviousSets(conn, item.ExerciseId, item.SessionId);
        for (var i = 0; i < Math.Max(1, item.TargetSets); i++)
        {
            var set = new SetEntry { SessionExerciseId = item.Id, SetIndex = i, RestSeconds = item.RestSeconds };
            Prefill(set, previous, item);
            Upsert(conn, set, now);
        }
    }

    private static void Prefill(SetEntry set, IReadOnlyList<SetEntry> previous, SessionExercise item)
    {
        var working = previous.Where(p => p.Kind != SetKind.Warmup).ToList();
        var match = working.ElementAtOrDefault(set.SetIndex) ?? working.LastOrDefault();
        set.WeightKg = match?.WeightKg;
        set.Reps = match?.Reps ?? (item.TargetRepsMin > 0 ? item.TargetRepsMin : null);
    }

    private static List<SessionSummary> Summaries(SQLiteConnection conn, string where, params object[] args) =>
        conn.Query<SummaryRow>($"""
            SELECT w.Id, w.Name, w.StartedAt, w.EndedAt,
              (SELECT COUNT(*) FROM SetEntry s JOIN SessionExercise x ON x.Id = s.SessionExerciseId
                WHERE x.SessionId = w.Id AND x.DeletedAt IS NULL AND s.DeletedAt IS NULL AND s.CompletedAt IS NOT NULL) AS SetsDone,
              (SELECT COALESCE(SUM(COALESCE(s.WeightKg, 0) * COALESCE(s.Reps, 0)), 0) FROM SetEntry s JOIN SessionExercise x ON x.Id = s.SessionExerciseId
                WHERE x.SessionId = w.Id AND x.DeletedAt IS NULL AND s.DeletedAt IS NULL AND s.CompletedAt IS NOT NULL AND s.Kind <> {(int)SetKind.Warmup}) AS VolumeKg
            FROM WorkoutSession w WHERE {where}
            """, args)
            .Select(r => new SessionSummary(r.Id, r.Name, r.StartedAt, (r.EndedAt ?? r.StartedAt) - r.StartedAt, r.SetsDone, r.VolumeKg))
            .ToList();
}
