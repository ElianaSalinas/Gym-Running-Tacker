using System.Text;
using GymTracker.Data;

namespace GymTracker.Data.Tests;

public class DatabaseTests
{
    [Fact]
    public async Task Open_AppliesAllMigrations()
    {
        await using var t = new TempDatabase();
        var c = await t.Db.GetConnectionAsync();
        Assert.Equal(Migrations.LatestVersion, await c.ExecuteScalarAsync<int>("PRAGMA user_version"));
    }

    [Fact]
    public async Task File_IsEncrypted_AtRest()
    {
        await using var t = new TempDatabase();
        var c = await t.Db.GetConnectionAsync();
        await c.ExecuteScalarAsync<int>("PRAGMA wal_checkpoint(TRUNCATE)");

        var header = new byte[16];
        await using (var fs = new FileStream(t.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            await fs.ReadExactlyAsync(header);

        Assert.NotEqual("SQLite format 3\0", Encoding.ASCII.GetString(header));
    }

    [Fact]
    public async Task Open_WithWrongKey_Fails()
    {
        await using var t = new TempDatabase("clave-buena");
        await t.Db.GetConnectionAsync();
        await t.Db.DisposeAsync();

        await using var wrong = new AppDatabase(t.Path, new FixedKeyProvider("clave-mala"));
        await Assert.ThrowsAnyAsync<Exception>(() => wrong.GetConnectionAsync());
    }

    [Fact]
    public async Task Reopen_WithSameKey_KeepsData()
    {
        await using var t = new TempDatabase();
        var repo = new SqliteRepository<GymTracker.Core.Entities.UserProfile>(t.Db, t.Clock);
        var saved = await repo.SaveAsync(new() { Name = "Eli" });
        await t.Db.DisposeAsync();

        await using var again = new AppDatabase(t.Path, new FixedKeyProvider("clave-de-prueba"));
        var repo2 = new SqliteRepository<GymTracker.Core.Entities.UserProfile>(again, t.Clock);
        var loaded = await repo2.GetAsync(saved.Value!.Id);
        Assert.True(loaded.IsSuccess);
        Assert.Equal("Eli", loaded.Value!.Name);
    }
}
