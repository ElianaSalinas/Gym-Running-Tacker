using System.Text;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;
using GymTracker.Data.Training;

namespace GymTracker.Data.Tests;

public class RoutineTests
{
    private static readonly Guid Bench = MuscleCatalog.DatasetExerciseId("0001");
    private static readonly Guid Squat = MuscleCatalog.DatasetExerciseId("0002");
    private static readonly Guid Run = MuscleCatalog.DatasetExerciseId("0003");

    private static async Task<(TempDatabase, RoutineRepository)> Setup()
    {
        var t = new TempDatabase();
        const string seed = """
            [{"s":"0001","n":"Bench press","t":0,"e":"Barra","b":"Pecho","p":["chest"],"x":[],"i":[]},
             {"s":"0002","n":"Squat","t":0,"e":"Barra","b":"Piernas","p":["quads"],"x":[],"i":[]},
             {"s":"0003","n":"Run","t":1,"e":"Peso corporal","b":"Cardio","p":["cardio"],"x":[],"i":[]}]
            """;
        await new ExerciseSeeder(t.Db, t.Clock).SeedAsync(() => Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(seed))));
        return (t, new RoutineRepository(t.Db, t.Clock));
    }

    [Fact]
    public async Task BuildRoutine_AndReadDetailInOrder()
    {
        var (t, repo) = await Setup();
        await using var _ = t;
        var routine = (await repo.SaveAsync(new Routine { Name = "Full body" })).Value!;
        var dayA = (await repo.AddDayAsync(routine.Id, "Día A")).Value!;
        var dayB = (await repo.AddDayAsync(routine.Id, "Día B")).Value!;
        await repo.AddExerciseAsync(dayA.Id, Bench);
        await repo.AddExerciseAsync(dayA.Id, Squat);
        var cardio = (await repo.AddExerciseAsync(dayB.Id, Run)).Value!;

        var detail = (await repo.GetDetailAsync(routine.Id)).Value!;
        Assert.Equal(["Día A", "Día B"], detail.Days.Select(d => d.Day.Name));
        Assert.Equal(["Bench press", "Squat"], detail.Days[0].Exercises.Select(e => e.ExerciseName));
        Assert.Equal(1, cardio.TargetSets); // cardio: una serie por defecto

        var summary = (await repo.ListSummariesAsync()).Value!.Single();
        Assert.Equal((2, 3), (summary.Days, summary.Exercises));
    }

    [Fact]
    public async Task Reorder_ChangesOrder_AndRejectsForeignIds()
    {
        var (t, repo) = await Setup();
        await using var _ = t;
        var routine = (await repo.SaveAsync(new Routine { Name = "R" })).Value!;
        var day = (await repo.AddDayAsync(routine.Id, "D")).Value!;
        var a = (await repo.AddExerciseAsync(day.Id, Bench)).Value!;
        var b = (await repo.AddExerciseAsync(day.Id, Squat)).Value!;

        Assert.True((await repo.ReorderExercisesAsync(day.Id, [b.Id, a.Id])).IsSuccess);
        var names = (await repo.GetDetailAsync(routine.Id)).Value!.Days[0].Exercises.Select(e => e.ExerciseName);
        Assert.Equal(["Squat", "Bench press"], names);

        var other = (await repo.AddDayAsync(routine.Id, "Otro")).Value!;
        Assert.False((await repo.ReorderExercisesAsync(other.Id, [a.Id])).IsSuccess);
        // El intento fallido no dejó cambios a medias.
        names = (await repo.GetDetailAsync(routine.Id)).Value!.Days[0].Exercises.Select(e => e.ExerciseName);
        Assert.Equal(["Squat", "Bench press"], names);
    }

    [Fact]
    public async Task Duplicate_IsDeepAndIndependent()
    {
        var (t, repo) = await Setup();
        await using var _ = t;
        var routine = (await repo.SaveAsync(new Routine { Name = "Original", Notes = "n" })).Value!;
        var day = (await repo.AddDayAsync(routine.Id, "Pierna")).Value!;
        var item = (await repo.AddExerciseAsync(day.Id, Squat)).Value!;
        item.TargetSets = 5; item.AlternativeExerciseId = Bench;
        await new SqliteRepository<RoutineExercise>(t.Db, t.Clock).SaveAsync(item);

        var copy = (await repo.DuplicateAsync(routine.Id, "Copia")).Value!;
        var copied = (await repo.GetDetailAsync(copy.Id)).Value!;
        var x = copied.Days.Single().Exercises.Single();
        Assert.Equal(("Copia", "n"), (copied.Routine.Name, copied.Routine.Notes));
        Assert.Equal((5, "Bench press"), (x.Item.TargetSets, x.AlternativeName));
        Assert.NotEqual(item.Id, x.Item.Id);
        Assert.NotEqual(day.Id, copied.Days[0].Day.Id);

        // Borrar la copia no toca el original.
        await repo.DeleteAsync(copy.Id);
        Assert.Single((await repo.GetDetailAsync(routine.Id)).Value!.Days);
    }

    [Fact]
    public async Task Delete_Cascades_AndRestoreBringsBackOnlyThoseChildren()
    {
        var (t, repo) = await Setup();
        await using var _ = t;
        var routine = (await repo.SaveAsync(new Routine { Name = "R" })).Value!;
        var keep = (await repo.AddDayAsync(routine.Id, "Queda")).Value!;
        var removedEarlier = (await repo.AddDayAsync(routine.Id, "Borrado antes")).Value!;
        await repo.AddExerciseAsync(keep.Id, Bench);
        await repo.DeleteDayCascadeAsync(removedEarlier.Id);

        t.Clock.Advance(TimeSpan.FromMinutes(1));
        await repo.DeleteAsync(routine.Id);
        Assert.Empty((await repo.ListSummariesAsync()).Value!);
        var c = await t.Db.GetConnectionAsync();
        Assert.Equal(0, await c.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM RoutineExercise WHERE DeletedAt IS NULL"));

        await repo.RestoreAsync(routine.Id);
        var detail = (await repo.GetDetailAsync(routine.Id)).Value!;
        Assert.Equal(["Queda"], detail.Days.Select(d => d.Day.Name));
        Assert.Single(detail.Days[0].Exercises);
    }

    [Fact]
    public async Task Backup_RoundTrips_TrainingTables()
    {
        var (t, repo) = await Setup();
        await using var _ = t;
        var routine = (await repo.SaveAsync(new Routine { Name = "R" })).Value!;
        var day = (await repo.AddDayAsync(routine.Id, "D")).Value!;
        await repo.AddExerciseAsync(day.Id, Bench);
        var json = new MemoryStream();
        await new Backup.BackupService(t.Db, t.Clock).ExportJsonAsync(json);

        await using var target = new TempDatabase("otra");
        json.Position = 0;
        Assert.True((await new Backup.BackupService(target.Db, target.Clock).ImportJsonAsync(json)).IsSuccess);
        var restored = (await new RoutineRepository(target.Db, target.Clock).GetDetailAsync(routine.Id)).Value!;
        Assert.Equal("Bench press", restored.Days.Single().Exercises.Single().ExerciseName);
    }
}
