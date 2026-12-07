using GymTracker.Core.Abstractions;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;

namespace GymTracker.Data;

public sealed class BodyMetricRepository(AppDatabase db, IClock clock)
    : SqliteRepository<BodyMetric>(db, clock), IBodyMetricRepository
{
    public Task<Result<IReadOnlyList<BodyMetric>>> ListForTypeAsync(Guid measurementTypeId, DateTime? sinceUtc = null) =>
        Run<IReadOnlyList<BodyMetric>>(async c =>
        {
            var rows = await c.QueryAsync<BodyMetric>(
                "SELECT * FROM BodyMetric WHERE DeletedAt IS NULL AND MeasurementTypeId = ? AND MeasuredAt >= ? ORDER BY MeasuredAt",
                measurementTypeId, sinceUtc ?? DateTime.MinValue);
            return Result<IReadOnlyList<BodyMetric>>.Ok(rows);
        });

    public Task<Result<IReadOnlyDictionary<Guid, BodyMetric>>> LatestPerTypeAsync() =>
        Run<IReadOnlyDictionary<Guid, BodyMetric>>(async c =>
        {
            var rows = await c.QueryAsync<BodyMetric>(
                """
                SELECT b.* FROM BodyMetric b
                WHERE b.DeletedAt IS NULL AND b.MeasuredAt = (
                    SELECT MAX(x.MeasuredAt) FROM BodyMetric x
                    WHERE x.DeletedAt IS NULL AND x.MeasurementTypeId = b.MeasurementTypeId)
                """);
            IReadOnlyDictionary<Guid, BodyMetric> latest = rows
                .GroupBy(r => r.MeasurementTypeId)
                .ToDictionary(g => g.Key, g => g.First());
            return Result<IReadOnlyDictionary<Guid, BodyMetric>>.Ok(latest);
        });
}
