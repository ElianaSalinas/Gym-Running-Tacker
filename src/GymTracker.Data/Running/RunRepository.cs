using GymTracker.Core.Abstractions;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;
using GymTracker.Core.Running;

namespace GymTracker.Data.Running;

public sealed class RunRepository(AppDatabase db, IClock clock) : SqliteRepository<RunSession>(db, clock), IRunRepository
{
    private const int Finished = (int)RunStatus.Finished;

    public Task<Result<RunSession?>> GetActiveAsync() =>
        Run(async c => Result<RunSession?>.Ok(await c.FindWithQueryAsync<RunSession>(
            "SELECT * FROM RunSession WHERE Status <> ? AND DeletedAt IS NULL ORDER BY StartedAt DESC LIMIT 1", Finished)));

    public Task<Result<RunSession>> StartAsync(string name) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            RunSession? run = null;
            await c.RunInTransactionAsync(conn =>
            {
                if (conn.ExecuteScalar<int>("SELECT COUNT(*) FROM RunSession WHERE Status <> ? AND DeletedAt IS NULL", Finished) > 0) return;
                run = new RunSession { Name = string.IsNullOrWhiteSpace(name) ? "Carrera" : name.Trim(), StartedAt = now, Status = RunStatus.Active };
                Upsert(conn, run, now);
            });
            return run is null ? Result<RunSession>.Fail("Ya hay una carrera en curso.") : Result<RunSession>.Ok(run);
        });

    public Task<Result> AppendAsync(RunSession run, IReadOnlyList<GeoSample> points) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            await c.RunInTransactionAsync(conn =>
            {
                var seq = conn.ExecuteScalar<int>("SELECT COALESCE(MAX(Seq), -1) FROM RunPoint WHERE RunId = ?", run.Id);
                foreach (var p in points)
                {
                    // Los puntos no se anotan uno a uno en el registro de cambios: van con la carrera.
                    conn.Insert(new RunPoint
                    {
                        RunId = run.Id, Seq = ++seq, Time = p.TimeUtc, Lat = p.Lat, Lon = p.Lon,
                        Altitude = p.Altitude, Accuracy = p.Accuracy, Segment = p.Segment,
                        CreatedAt = now, UpdatedAt = now,
                    });
                }
                Upsert(conn, run, now);
            });
            return Result.Ok();
        });

    public Task<Result<IReadOnlyList<GeoSample>>> GetPointsAsync(Guid runId) =>
        Run<IReadOnlyList<GeoSample>>(async c =>
        {
            var rows = await c.QueryAsync<RunPoint>("SELECT * FROM RunPoint WHERE RunId = ? AND DeletedAt IS NULL ORDER BY Seq", runId);
            return Result<IReadOnlyList<GeoSample>>.Ok(rows
                .Select(r => new GeoSample(DateTime.SpecifyKind(r.Time, DateTimeKind.Utc), r.Lat, r.Lon, r.Altitude, r.Accuracy, r.Segment))
                .ToList());
        });

    public async Task<Result<RunSession>> FinishAsync(Guid runId)
    {
        var points = await GetPointsAsync(runId);
        if (!points.IsSuccess) return Result<RunSession>.Fail(points.Error!);
        var stats = RunMath.Compute(points.Value!);
        return await Run(async c =>
        {
            var now = _clock.UtcNow;
            RunSession? run = null;
            await c.RunInTransactionAsync(conn =>
            {
                run = conn.Find<RunSession>(runId);
                if (run is null || run.IsDeleted) { run = null; return; }
                run.Status = RunStatus.Finished;
                run.EndedAt ??= now;
                run.DistanceM = stats.DistanceM;
                run.MovingSeconds = stats.MovingSeconds;
                run.ElevationGainM = stats.ElevationGainM;
                run.ElapsedSeconds = Math.Max(run.ElapsedSeconds, stats.MovingSeconds);
                Upsert(conn, run, now);
            });
            return run is null ? Result<RunSession>.Fail("La carrera no existe.") : Result<RunSession>.Ok(run);
        });
    }

    public Task<Result<IReadOnlyList<RunSession>>> ListFinishedAsync(int limit = 100) =>
        Run<IReadOnlyList<RunSession>>(async c => Result<IReadOnlyList<RunSession>>.Ok(await c.QueryAsync<RunSession>(
            "SELECT * FROM RunSession WHERE Status = ? AND DeletedAt IS NULL ORDER BY StartedAt DESC LIMIT ?", Finished, limit)));

    public Task<Result<IReadOnlyList<RunSession>>> ListFinishedSinceAsync(DateTime sinceUtc) =>
        Run<IReadOnlyList<RunSession>>(async c => Result<IReadOnlyList<RunSession>>.Ok(await c.QueryAsync<RunSession>(
            "SELECT * FROM RunSession WHERE Status = ? AND DeletedAt IS NULL AND StartedAt >= ? ORDER BY StartedAt", Finished, sinceUtc)));

    public Task<Result<RunSession>> SaveTreadmillAsync(RunSession run, IReadOnlyList<RunInterval> intervals) =>
        Run(async c =>
        {
            var valid = intervals.Where(i => i.Seconds > 0 && i.DistanceM >= 0).ToList();
            if (valid.Count == 0) return Result<RunSession>.Fail("Añade al menos un tramo con duración.");
            var now = _clock.UtcNow;
            await c.RunInTransactionAsync(conn =>
            {
                run.Kind = RunKind.Treadmill;
                run.Status = RunStatus.Finished;
                if (string.IsNullOrWhiteSpace(run.Name)) run.Name = "Caminadora";
                run.MovingSeconds = valid.Sum(i => i.Seconds);
                run.ElapsedSeconds = run.MovingSeconds;
                run.DistanceM = valid.Sum(i => i.DistanceM);
                run.EndedAt = run.StartedAt.AddSeconds(run.MovingSeconds);
                Upsert(conn, run, now);

                foreach (var old in conn.Query<RunInterval>("SELECT * FROM RunInterval WHERE RunId = ? AND DeletedAt IS NULL", run.Id))
                    MarkDeleted<RunInterval>(conn, old.Id, deleted: true, now);
                var seq = 0;
                foreach (var i in valid)
                {
                    Upsert(conn, new RunInterval
                    {
                        RunId = run.Id, Seq = seq++, Seconds = i.Seconds, DistanceM = i.DistanceM, InclinePercent = i.InclinePercent,
                    }, now);
                }
            });
            return Result<RunSession>.Ok(run);
        });

    public Task<Result<IReadOnlyList<RunInterval>>> GetIntervalsAsync(Guid runId) =>
        Run<IReadOnlyList<RunInterval>>(async c => Result<IReadOnlyList<RunInterval>>.Ok(await c.QueryAsync<RunInterval>(
            "SELECT * FROM RunInterval WHERE RunId = ? AND DeletedAt IS NULL ORDER BY Seq", runId)));

    public override Task<Result> DeleteAsync(Guid id) => Cascade(id, deleted: true);

    public override Task<Result> RestoreAsync(Guid id) => Cascade(id, deleted: false);

    /// <summary>La carrera va a la papelera (o vuelve) con sus puntos y tramos.</summary>
    private Task<Result> Cascade(Guid runId, bool deleted) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var found = false;
            await c.RunInTransactionAsync(conn =>
            {
                var run = conn.Find<RunSession>(runId);
                if (run is null) return;
                found = true;
                foreach (var table in new[] { nameof(RunPoint), nameof(RunInterval) })
                {
                    if (deleted)
                        conn.Execute($"UPDATE {table} SET DeletedAt = ?, UpdatedAt = ? WHERE RunId = ? AND DeletedAt IS NULL", now, now, runId);
                    else
                        conn.Execute($"UPDATE {table} SET DeletedAt = NULL, UpdatedAt = ? WHERE RunId = ? AND DeletedAt = ?", now, runId, run.DeletedAt);
                }
                MarkDeleted<RunSession>(conn, runId, deleted, now);
            });
            return found ? Result.Ok() : Result.Fail("La carrera no existe.");
        });
}
