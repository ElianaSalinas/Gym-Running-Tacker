using GymTracker.Core.Entities;

namespace GymTracker.Data.Tests;

public class TrashMaintenanceTests
{
    [Fact]
    public async Task PurgesExpiredRows_AcrossTables()
    {
        await using var t = new TempDatabase();
        var repo = new SqliteRepository<UserProfile>(t.Db, t.Clock);
        var gone = (await repo.SaveAsync(new UserProfile { Name = "x" })).Value!;
        var kept = (await repo.SaveAsync(new UserProfile { Name = "y" })).Value!;
        await repo.DeleteAsync(gone.Id);

        t.Clock.Advance(TimeSpan.FromDays(31));
        var purged = await new TrashMaintenance(t.Db, t.Clock).PurgeExpiredAsync();

        Assert.True(purged.IsSuccess, purged.Error);
        Assert.Equal(1, purged.Value);
        Assert.False((await repo.GetAsync(gone.Id)).IsSuccess);
        Assert.True((await repo.GetAsync(kept.Id)).IsSuccess);
    }
}
