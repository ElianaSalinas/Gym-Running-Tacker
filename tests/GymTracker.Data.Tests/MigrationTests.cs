using GymTracker.Core.Body;
using GymTracker.Core.Entities;
using GymTracker.Core.Units;
using SQLite;

namespace GymTracker.Data.Tests;

public class MigrationTests
{
    [Fact]
    public async Task FreshInstall_SeedsCatalog()
    {
        await using var t = new TempDatabase();
        var types = (await new SqliteRepository<MeasurementType>(t.Db, t.Clock).ListAsync()).Value!;
        Assert.Equal(MeasurementCatalog.BuiltIn.Count, types.Count);
        Assert.Contains(types, x => x.Id == MeasurementCatalog.WeightId && x.Kind == MeasurementKind.Mass);
    }

    /// <summary>Una base creada por la versión 1 (la que ya está en el teléfono) sube a la 2 sin perder datos.</summary>
    [Fact]
    public async Task Version1Database_UpgradesAndKeepsUnitChoice()
    {
        await using var t = new TempDatabase();
        var id = Guid.NewGuid();
        using (var v1 = new SQLiteConnection(new SQLiteConnectionString(t.Path, AppDatabase.OpenFlags, true, key: "clave-de-prueba")))
        {
            v1.Execute("""
                CREATE TABLE UserProfile (Id varchar(36) PRIMARY KEY NOT NULL, CreatedAt bigint, UpdatedAt bigint, DeletedAt bigint,
                  Name varchar, BirthDate bigint, Sex integer, HeightCm float, UnitSystem integer, Theme integer)
                """);
            v1.Execute("CREATE TABLE ChangeLogEntry (Id varchar(36) PRIMARY KEY NOT NULL, TableName varchar, RowId varchar(36), Op integer, ChangedAt bigint)");
            v1.Execute("INSERT INTO UserProfile (Id, CreatedAt, UpdatedAt, Name, Sex, HeightCm, UnitSystem, Theme) VALUES (?, 1, 1, 'Eli', 1, 165, 1, 2)", id.ToString());
            v1.Execute("PRAGMA user_version = 1");
        }

        var profile = (await new SqliteRepository<UserProfile>(t.Db, t.Clock).GetAsync(id)).Value!;
        Assert.Equal("Eli", profile.Name);
        Assert.Equal(165, profile.HeightCm);
        Assert.Equal(MassUnit.Lb, profile.WeightUnit);
        Assert.Equal(HeightUnit.FeetInches, profile.HeightUnit);
        Assert.Equal(LengthUnit.In, profile.MeasureUnit);

        var c = await t.Db.GetConnectionAsync();
        Assert.Equal(Migrations.LatestVersion, await c.ExecuteScalarAsync<int>("PRAGMA user_version"));
    }
}
