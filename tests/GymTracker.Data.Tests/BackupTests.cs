using System.IO.Compression;
using System.Text;
using GymTracker.Core.Entities;
using GymTracker.Core.Units;
using GymTracker.Data.Backup;

namespace GymTracker.Data.Tests;

public class BackupTests
{
    [Fact]
    public async Task Json_ExportThenImport_IntoCleanInstall_IsLossless()
    {
        var json = new MemoryStream();
        UserProfile original, trashed;

        await using (var source = new TempDatabase("clave-a"))
        {
            var repo = new SqliteRepository<UserProfile>(source.Db, source.Clock);
            original = (await repo.SaveAsync(new UserProfile
            {
                Name = "Eliana, \"la de las pesas\"",
                HeightCm = 165.5,
                BirthDate = new DateTime(1995, 4, 2),
                WeightUnit = MassUnit.Lb,
                HeightUnit = HeightUnit.FeetInches,
                Sex = Sex.Female,
            })).Value!;
            trashed = (await repo.SaveAsync(new UserProfile { Name = "borrada" })).Value!;
            await repo.DeleteAsync(trashed.Id);

            var export = await new BackupService(source.Db, source.Clock).ExportJsonAsync(json);
            Assert.True(export.IsSuccess, export.Error);
        }

        await using var target = new TempDatabase("clave-b");
        json.Position = 0;
        var import = await new BackupService(target.Db, target.Clock).ImportJsonAsync(json);
        Assert.True(import.IsSuccess, import.Error);

        var repo2 = new SqliteRepository<UserProfile>(target.Db, target.Clock);
        var restored = (await repo2.GetAsync(original.Id)).Value!;
        Assert.Equal(original.Name, restored.Name);
        Assert.Equal(original.HeightCm, restored.HeightCm);
        Assert.Equal(original.BirthDate, restored.BirthDate);
        Assert.Equal(original.WeightUnit, restored.WeightUnit);
        Assert.Equal(original.HeightUnit, restored.HeightUnit);
        Assert.Equal(original.Sex, restored.Sex);
        Assert.Equal(original.CreatedAt, restored.CreatedAt);
        Assert.True((await repo2.GetAsync(trashed.Id)).Value!.IsDeleted);

        var c = await target.Db.GetConnectionAsync();
        Assert.Equal(3, await c.Table<ChangeLogEntry>().CountAsync()); // insert, insert, delete
    }

    [Fact]
    public async Task Import_IsIdempotent()
    {
        await using var t = new TempDatabase();
        await new SqliteRepository<UserProfile>(t.Db, t.Clock).SaveAsync(new UserProfile { Name = "Eli" });
        var backup = new BackupService(t.Db, t.Clock);
        var json = new MemoryStream();
        await backup.ExportJsonAsync(json);

        json.Position = 0;
        await backup.ImportJsonAsync(json);
        json.Position = 0;
        await backup.ImportJsonAsync(json);

        Assert.Single((await new SqliteRepository<UserProfile>(t.Db, t.Clock).ListAsync()).Value!);
    }

    [Fact]
    public async Task Import_RejectsForeignFile()
    {
        await using var t = new TempDatabase();
        var r = await new BackupService(t.Db, t.Clock)
            .ImportJsonAsync(new MemoryStream(Encoding.UTF8.GetBytes("{\"hola\":1}")));
        Assert.False(r.IsSuccess);
    }

    [Fact]
    public async Task Import_RejectsNewerSchema()
    {
        await using var t = new TempDatabase();
        var body = $"{{\"format\":\"{BackupService.FormatId}\",\"schemaVersion\":{Migrations.LatestVersion + 1},\"tables\":{{}}}}";
        var r = await new BackupService(t.Db, t.Clock).ImportJsonAsync(new MemoryStream(Encoding.UTF8.GetBytes(body)));
        Assert.False(r.IsSuccess);
    }

    [Fact]
    public async Task Csv_HasOneFilePerTable_WithEscapedValues()
    {
        await using var t = new TempDatabase();
        await new SqliteRepository<UserProfile>(t.Db, t.Clock).SaveAsync(new UserProfile { Name = "Eli, \"Pesas\"" });
        var zipStream = new MemoryStream();
        Assert.True((await new BackupService(t.Db, t.Clock).ExportCsvZipAsync(zipStream)).IsSuccess);

        zipStream.Position = 0;
        using var zip = new ZipArchive(zipStream);
        Assert.Equal(EntityRegistry.All.Count, zip.Entries.Count);
        using var reader = new StreamReader(zip.GetEntry("UserProfile.csv")!.Open());
        var text = await reader.ReadToEndAsync();
        Assert.StartsWith("Id,", text.TrimStart('﻿'));
        Assert.Contains("\"Eli, \"\"Pesas\"\"\"", text);
    }
}
