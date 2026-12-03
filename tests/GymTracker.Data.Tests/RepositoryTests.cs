using GymTracker.Core.Entities;
using GymTracker.Core.Units;

namespace GymTracker.Data.Tests;

public class RepositoryTests
{
    private static async Task<List<ChangeLogEntry>> Changes(TempDatabase t)
    {
        var c = await t.Db.GetConnectionAsync();
        return await c.Table<ChangeLogEntry>().ToListAsync();
    }

    [Fact]
    public async Task Save_InsertsThenUpdates_KeepingCreatedAt()
    {
        await using var t = new TempDatabase();
        var repo = new SqliteRepository<UserProfile>(t.Db, t.Clock);

        var p = (await repo.SaveAsync(new UserProfile { Name = "Eli", HeightCm = 165 })).Value!;
        var created = p.CreatedAt;
        t.Clock.Advance(TimeSpan.FromHours(1));
        p.UnitSystem = UnitSystem.Imperial;
        await repo.SaveAsync(p);

        var loaded = (await repo.GetAsync(p.Id)).Value!;
        Assert.Equal(UnitSystem.Imperial, loaded.UnitSystem);
        Assert.Equal(165, loaded.HeightCm);
        Assert.Equal(created, loaded.CreatedAt);
        Assert.Equal(t.Clock.UtcNow, loaded.UpdatedAt);
        Assert.Equal([ChangeOp.Insert, ChangeOp.Update], (await Changes(t)).Select(x => x.Op));
    }

    [Fact]
    public async Task Delete_MovesToTrash_AndRestoreBringsBack()
    {
        await using var t = new TempDatabase();
        var repo = new SqliteRepository<UserProfile>(t.Db, t.Clock);
        var p = (await repo.SaveAsync(new UserProfile { Name = "Eli" })).Value!;

        Assert.True((await repo.DeleteAsync(p.Id)).IsSuccess);
        Assert.Empty((await repo.ListAsync()).Value!);
        Assert.Single((await repo.ListTrashAsync()).Value!);

        Assert.True((await repo.RestoreAsync(p.Id)).IsSuccess);
        Assert.Single((await repo.ListAsync()).Value!);
        Assert.Empty((await repo.ListTrashAsync()).Value!);
    }

    [Fact]
    public async Task Purge_RemovesOnlyItemsOlderThan30Days()
    {
        await using var t = new TempDatabase();
        var repo = new SqliteRepository<UserProfile>(t.Db, t.Clock);
        var old = (await repo.SaveAsync(new UserProfile { Name = "vieja" })).Value!;
        await repo.DeleteAsync(old.Id);

        t.Clock.Advance(TimeSpan.FromDays(20));
        var recent = (await repo.SaveAsync(new UserProfile { Name = "reciente" })).Value!;
        await repo.DeleteAsync(recent.Id);

        t.Clock.Advance(TimeSpan.FromDays(11)); // vieja: 31 días; reciente: 11 días
        var purged = await repo.PurgeTrashAsync();

        Assert.Equal(1, purged.Value);
        Assert.False((await repo.GetAsync(old.Id)).IsSuccess);
        Assert.True((await repo.GetAsync(recent.Id)).IsSuccess);
        Assert.Contains(await Changes(t), x => x.Op == ChangeOp.Purge && x.RowId == old.Id);
    }

    [Fact]
    public async Task Missing_Ids_ReturnFailure_NotException()
    {
        await using var t = new TempDatabase();
        var repo = new SqliteRepository<UserProfile>(t.Db, t.Clock);
        Assert.False((await repo.GetAsync(Guid.NewGuid())).IsSuccess);
        Assert.False((await repo.DeleteAsync(Guid.NewGuid())).IsSuccess);
    }
}
