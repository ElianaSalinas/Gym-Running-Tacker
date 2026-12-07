using GymTracker.Core.Activity;
using GymTracker.Core.Entities;
using GymTracker.Data.Activity;

namespace GymTracker.Data.Tests;

public class ActivityTests
{
    private static readonly DateTime Today = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Local);

    [Fact]
    public async Task Sync_InsertsAndUpdates_ButNeverOverwritesManual()
    {
        await using var t = new TempDatabase();
        var repo = new ActivityRepository(t.Db, t.Clock);
        await repo.SaveManualAsync(Today.AddDays(-1), 12000, 9000, 400, 60);

        var changed = (await repo.ApplySyncAsync([
            new ActivitySample(Today.AddDays(-2), 5000, 3500, 150, 20),
            new ActivitySample(Today.AddDays(-1), 3000, 2000, 90, 10), // manual: se ignora
            new ActivitySample(Today, 1200, 800, 30, 0),
            new ActivitySample(Today.AddDays(-3), 0, 0, 0, 0),           // vacío: no crea fila
        ])).Value;
        Assert.Equal(2, changed);

        var list = (await repo.ListAsync(Today.AddDays(-7), Today)).Value!;
        Assert.Equal([5000L, 12000L, 1200L], list.Select(d => d.Steps));
        Assert.Equal(ActivitySource.Manual, list[1].Source);

        Assert.Equal(1, (await repo.ApplySyncAsync([new ActivitySample(Today, 4000, 2800, 100, 15)])).Value);
        Assert.Equal(0, (await repo.ApplySyncAsync([new ActivitySample(Today, 4000, 2800, 100, 15)])).Value);
        Assert.Equal(4000, (await repo.GetDayAsync(Today.AddHours(20))).Value!.Steps);
    }

    [Fact]
    public async Task ClearManual_LetsSyncWriteAgain()
    {
        await using var t = new TempDatabase();
        var repo = new ActivityRepository(t.Db, t.Clock);
        await repo.SaveManualAsync(Today, 10000, 7000, 0, 0);
        Assert.True((await repo.ClearManualAsync(Today)).IsSuccess);
        Assert.False((await repo.ClearManualAsync(Today)).IsSuccess);

        await repo.ApplySyncAsync([new ActivitySample(Today, 6500, 4600, 200, 25)]);
        var day = (await repo.GetDayAsync(Today)).Value!;
        Assert.Equal((6500L, ActivitySource.HealthConnect), (day.Steps, day.Source));
        Assert.Single((await repo.ListAsync(Today, Today)).Value!);
    }

    [Fact]
    public async Task Manual_IsValidated()
    {
        await using var t = new TempDatabase();
        var repo = new ActivityRepository(t.Db, t.Clock);
        Assert.False((await repo.SaveManualAsync(Today, -5, 0, 0, 0)).IsSuccess);
        Assert.False((await repo.SaveManualAsync(Today, 500_000, 0, 0, 0)).IsSuccess);
        Assert.Null((await repo.GetDayAsync(Today)).Value);
    }
}
