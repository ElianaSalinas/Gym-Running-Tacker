using GymTracker.Core.Abstractions;
using GymTracker.Core.Activity;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;
using SQLite;

namespace GymTracker.Data.Activity;

public sealed class ActivityRepository(AppDatabase db, IClock clock)
    : SqliteRepository<DailyActivity>(db, clock), IActivityRepository
{
    public Task<Result<DailyActivity?>> GetDayAsync(DateTime day) =>
        Run<DailyActivity?>(async c => Result<DailyActivity?>.Ok((await c.QueryAsync<DailyActivity>(
            "SELECT * FROM DailyActivity WHERE Day = ? AND DeletedAt IS NULL", ActivityMath.DayKey(day))).FirstOrDefault()));

    public Task<Result<IReadOnlyList<DailyActivity>>> ListAsync(DateTime from, DateTime to) =>
        Run<IReadOnlyList<DailyActivity>>(async c => Result<IReadOnlyList<DailyActivity>>.Ok(await c.QueryAsync<DailyActivity>(
            "SELECT * FROM DailyActivity WHERE Day >= ? AND Day <= ? AND DeletedAt IS NULL ORDER BY Day",
            ActivityMath.DayKey(from), ActivityMath.DayKey(to))));

    public Task<Result<DailyActivity>> SaveManualAsync(DateTime day, long steps, double distanceM, double activeKcal, double activeMin) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            DailyActivity? row = null;
            string? error = null;
            await c.RunInTransactionAsync(conn =>
            {
                row = Find(conn, day) ?? new DailyActivity { Day = ActivityMath.DayKey(day) };
                (row.Steps, row.DistanceM, row.ActiveKcal, row.ActiveMin) = (steps, distanceM, activeKcal, activeMin);
                row.Source = ActivitySource.Manual;
                error = ActivityMath.Validate(row);
                if (error is null) Upsert(conn, row, now);
            });
            return error is null ? Result<DailyActivity>.Ok(row!) : Result<DailyActivity>.Fail(error);
        });

    public Task<Result> ClearManualAsync(DateTime day) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var found = false;
            await c.RunInTransactionAsync(conn =>
            {
                if (Find(conn, day) is not { Source: ActivitySource.Manual } row) return;
                found = true;
                // Queda en cero hasta la próxima sincronización (la fila no se borra: un día, una fila).
                (row.Steps, row.DistanceM, row.ActiveKcal, row.ActiveMin) = (0, 0, 0, 0);
                row.Source = ActivitySource.HealthConnect;
                row.SyncedAt = null;
                Upsert(conn, row, now);
            });
            return found ? Result.Ok() : Result.Fail("Ese día no tiene un registro manual.");
        });

    public Task<Result<int>> ApplySyncAsync(IReadOnlyList<ActivitySample> samples) =>
        Run(async c =>
        {
            var now = _clock.UtcNow;
            var changed = 0;
            await c.RunInTransactionAsync(conn =>
            {
                foreach (var s in samples)
                {
                    var row = Find(conn, s.Day);
                    if (row?.Source == ActivitySource.Manual) continue;
                    if (row is null && s.Steps == 0 && s.DistanceM == 0 && s.ActiveKcal == 0 && s.ActiveMin == 0) continue;
                    row ??= new DailyActivity { Day = ActivityMath.DayKey(s.Day) };
                    var same = row.Steps == s.Steps && Math.Abs(row.DistanceM - s.DistanceM) < 0.5
                               && Math.Abs(row.ActiveKcal - s.ActiveKcal) < 0.5 && Math.Abs(row.ActiveMin - s.ActiveMin) < 0.5;
                    row.SyncedAt = now;
                    if (same && row.CreatedAt != default) { conn.Update(row); continue; } // sin cambios: no llena el registro de cambios
                    (row.Steps, row.DistanceM, row.ActiveKcal, row.ActiveMin) = (s.Steps, s.DistanceM, s.ActiveKcal, s.ActiveMin);
                    row.Source = ActivitySource.HealthConnect;
                    Upsert(conn, row, now);
                    changed++;
                }
            });
            return Result<int>.Ok(changed);
        });

    private static DailyActivity? Find(SQLiteConnection conn, DateTime day) =>
        conn.Query<DailyActivity>("SELECT * FROM DailyActivity WHERE Day = ? AND DeletedAt IS NULL", ActivityMath.DayKey(day)).FirstOrDefault();
}
