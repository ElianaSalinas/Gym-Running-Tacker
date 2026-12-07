using GymTracker.Core.Body;
using GymTracker.Core.Entities;

namespace GymTracker.Data.Tests;

public class BodyMetricRepositoryTests
{
    private static readonly Guid Waist = MeasurementCatalog.IdFor("waist");

    [Fact]
    public async Task ListForType_ReturnsOnlyThatType_InDateOrder_WithoutTrash()
    {
        await using var t = new TempDatabase();
        var repo = new BodyMetricRepository(t.Db, t.Clock);
        var day = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

        await repo.SaveAsync(new BodyMetric { MeasurementTypeId = MeasurementCatalog.WeightId, MeasuredAt = day.AddDays(2), ValueSi = 60 });
        await repo.SaveAsync(new BodyMetric { MeasurementTypeId = MeasurementCatalog.WeightId, MeasuredAt = day, ValueSi = 61 });
        var deleted = (await repo.SaveAsync(new BodyMetric { MeasurementTypeId = MeasurementCatalog.WeightId, MeasuredAt = day.AddDays(1), ValueSi = 99 })).Value!;
        await repo.DeleteAsync(deleted.Id);
        await repo.SaveAsync(new BodyMetric { MeasurementTypeId = Waist, MeasuredAt = day, ValueSi = 70 });

        var weights = (await repo.ListForTypeAsync(MeasurementCatalog.WeightId)).Value!;
        Assert.Equal([61.0, 60.0], weights.Select(w => w.ValueSi));

        var recent = (await repo.ListForTypeAsync(MeasurementCatalog.WeightId, day.AddDays(1))).Value!;
        Assert.Single(recent);
    }

    [Fact]
    public async Task LatestPerType_PicksNewestNonDeleted()
    {
        await using var t = new TempDatabase();
        var repo = new BodyMetricRepository(t.Db, t.Clock);
        var day = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

        await repo.SaveAsync(new BodyMetric { MeasurementTypeId = MeasurementCatalog.WeightId, MeasuredAt = day, ValueSi = 61 });
        var newest = (await repo.SaveAsync(new BodyMetric { MeasurementTypeId = MeasurementCatalog.WeightId, MeasuredAt = day.AddDays(3), ValueSi = 59 })).Value!;
        await repo.SaveAsync(new BodyMetric { MeasurementTypeId = Waist, MeasuredAt = day, ValueSi = 70 });

        var latest = (await repo.LatestPerTypeAsync()).Value!;
        Assert.Equal(59, latest[MeasurementCatalog.WeightId].ValueSi);
        Assert.Equal(70, latest[Waist].ValueSi);

        await repo.DeleteAsync(newest.Id);
        latest = (await repo.LatestPerTypeAsync()).Value!;
        Assert.Equal(61, latest[MeasurementCatalog.WeightId].ValueSi);
    }
}
