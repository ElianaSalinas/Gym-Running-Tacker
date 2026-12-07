using System.Text;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;
using GymTracker.Data.Training;

namespace GymTracker.Data.Tests;

public class SessionTests
{
    private static readonly Guid Bench = MuscleCatalog.DatasetExerciseId("0001");
    private static readonly Guid Squat = MuscleCatalog.DatasetExerciseId("0002");
    private static readonly Guid Dumbbell = MuscleCatalog.DatasetExerciseId("0003");

    private sealed record Fixture(TempDatabase T, SessionRepository Sessions, Guid DayId) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => T.DisposeAsync();
    }

    private static async Task<Fixture> Setup()
    {
        var t = new TempDatabase();
        const string seed = """
            [{"s":"0001","n":"Bench press","t":0,"e":"Barra","b":"Pecho","p":["chest"],"x":[],"i":[]},
             {"s":"0002","n":"Squat","t":0,"e":"Barra","b":"Piernas","p":["quads"],"x":[],"i":[]},
             {"s":"0003","n":"Dumbbell press","t":0,"e":"Mancuernas","b":"Pecho","p":["chest"],"x":[],"i":[]}]
            """;
        await new ExerciseSeeder(t.Db, t.Clock).SeedAsync(() => Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(seed))));
        var routines = new RoutineRepository(t.Db, t.Clock);
        var routine = (await routines.SaveAsync(new Routine { Name = "Fuerza" })).Value!;
        var day = (await routines.AddDayAsync(routine.Id, "Día A")).Value!;
        var bench = (await routines.AddExerciseAsync(day.Id, Bench)).Value!;
        bench.TargetSets = 2; bench.RestSeconds = 120; bench.AlternativeExerciseId = Dumbbell;
        await routines.SaveAsync(routine);
        await routines.SaveExerciseForTest(t, bench);
        await routines.AddExerciseAsync(day.Id, Squat);
        return new Fixture(t, new SessionRepository(t.Db, t.Clock), day.Id);
    }

    private static async Task DoAllSets(SessionRepository repo, Guid sessionId, double kg, int reps, FakeClock clock)
    {
        var detail = (await repo.GetDetailAsync(sessionId)).Value!;
        foreach (var set in detail.Exercises.SelectMany(e => e.Sets))
        {
            set.WeightKg = kg; set.Reps = reps; set.CompletedAt = clock.UtcNow;
            Assert.True((await repo.SaveSetAsync(set)).IsSuccess);
        }
    }

    [Fact]
    public async Task Start_CopiesDayPlan_AndOnlyOneActive()
    {
        await using var f = await Setup();
        var session = (await f.Sessions.StartAsync(f.DayId, "Día A")).Value!;

        var detail = (await f.Sessions.GetDetailAsync(session.Id)).Value!;
        Assert.Equal(["Bench press", "Squat"], detail.Exercises.Select(e => e.ExerciseName));
        var bench = detail.Exercises[0];
        Assert.Equal(2, bench.Sets.Count);
        Assert.Equal(120, bench.Item.RestSeconds);
        Assert.Equal(Dumbbell, bench.AlternativeExerciseId);
        Assert.All(bench.Sets, s => Assert.Equal(8, s.Reps)); // sin historial: repeticiones mínimas
        Assert.Empty(bench.Previous);

        Assert.Equal(session.Id, (await f.Sessions.GetActiveAsync()).Value!.Id);
        Assert.False((await f.Sessions.StartAsync(null, "Otro")).IsSuccess);
    }

    [Fact]
    public async Task Finish_DropsUndoneSets_AndNextSessionShowsPrevious()
    {
        await using var f = await Setup();
        var first = (await f.Sessions.StartAsync(f.DayId, "Día A")).Value!;
        var detail = (await f.Sessions.GetDetailAsync(first.Id)).Value!;
        var benchSets = detail.Exercises[0].Sets;
        benchSets[0].WeightKg = 60; benchSets[0].Reps = 10; benchSets[0].CompletedAt = f.T.Clock.UtcNow;
        benchSets[1].WeightKg = 62.5; benchSets[1].Reps = 8; benchSets[1].CompletedAt = f.T.Clock.UtcNow;
        await f.Sessions.SaveSetAsync(benchSets[0]);
        await f.Sessions.SaveSetAsync(benchSets[1]);
        f.T.Clock.Advance(TimeSpan.FromMinutes(45));

        var summary = (await f.Sessions.FinishAsync(first.Id, "Bien")).Value!;
        Assert.Equal(2, summary.SetsDone);
        Assert.Equal(60 * 10 + 62.5 * 8, summary.VolumeKg);
        Assert.Equal(TimeSpan.FromMinutes(45), summary.Duration);
        Assert.Null((await f.Sessions.GetActiveAsync()).Value);

        var finished = (await f.Sessions.GetDetailAsync(first.Id)).Value!;
        Assert.Equal(["Bench press"], finished.Exercises.Select(e => e.ExerciseName)); // la sentadilla no se hizo

        f.T.Clock.Advance(TimeSpan.FromDays(2));
        var second = (await f.Sessions.StartAsync(f.DayId, "Día A")).Value!;
        var bench = (await f.Sessions.GetDetailAsync(second.Id)).Value!.Exercises[0];
        Assert.Equal([60.0, 62.5], bench.Previous.Select(p => p.WeightKg!.Value));
        Assert.Equal([60.0, 62.5], bench.Sets.Select(s => s.WeightKg!.Value)); // prellenado con la última vez
        Assert.Equal([10, 8], bench.Sets.Select(s => s.Reps!.Value));
        Assert.All(bench.Sets, s => Assert.False(s.IsDone));

        var history = (await f.Sessions.ListHistoryAsync()).Value!;
        Assert.Equal([first.Id], history.Select(h => h.Id));
    }

    [Fact]
    public async Task Replace_KeepsLinkToOriginal_AndCanSwapBack()
    {
        await using var f = await Setup();
        var session = (await f.Sessions.StartAsync(f.DayId, "Día A")).Value!;
        var item = (await f.Sessions.GetDetailAsync(session.Id)).Value!.Exercises[0].Item;

        Assert.True((await f.Sessions.ReplaceExerciseAsync(item.Id, Dumbbell)).IsSuccess);
        var swapped = (await f.Sessions.GetDetailAsync(session.Id)).Value!.Exercises[0];
        Assert.Equal("Dumbbell press", swapped.ExerciseName);
        Assert.Equal("Bench press", swapped.ReplacedName);
        Assert.Equal(Dumbbell, swapped.AlternativeExerciseId); // sigue saliendo del plan original

        await f.Sessions.ReplaceExerciseAsync(item.Id, Bench);
        var back = (await f.Sessions.GetDetailAsync(session.Id)).Value!.Exercises[0];
        Assert.Equal("Bench press", back.ExerciseName);
        Assert.Null(back.ReplacedName);
    }

    [Fact]
    public async Task AddSet_CopiesLast_AndDeleteRenumbers()
    {
        await using var f = await Setup();
        var session = (await f.Sessions.StartAsync(f.DayId, "Día A")).Value!;
        var bench = (await f.Sessions.GetDetailAsync(session.Id)).Value!.Exercises[0];
        var last = bench.Sets[^1];
        last.WeightKg = 70; last.Reps = 6;
        await f.Sessions.SaveSetAsync(last);

        var added = (await f.Sessions.AddSetAsync(bench.Item.Id)).Value!;
        Assert.Equal((2, 70.0, 6), (added.SetIndex, added.WeightKg!.Value, added.Reps!.Value));

        await f.Sessions.DeleteSetAsync(bench.Sets[0].Id);
        var sets = (await f.Sessions.GetDetailAsync(session.Id)).Value!.Exercises[0].Sets;
        Assert.Equal([0, 1], sets.Select(s => s.SetIndex));
        Assert.Equal(added.Id, sets[1].Id);
    }

    [Fact]
    public async Task FreeSession_AddExercise_AndRemove()
    {
        await using var f = await Setup();
        var session = (await f.Sessions.StartAsync(null, "Entreno libre")).Value!;
        Assert.Empty((await f.Sessions.GetDetailAsync(session.Id)).Value!.Exercises);

        var item = (await f.Sessions.AddExerciseAsync(session.Id, Squat)).Value!;
        var detail = (await f.Sessions.GetDetailAsync(session.Id)).Value!;
        Assert.Equal(3, detail.Exercises.Single().Sets.Count);
        Assert.Null(detail.Exercises.Single().AlternativeExerciseId);

        await f.Sessions.RemoveExerciseAsync(item.Id);
        Assert.Empty((await f.Sessions.GetDetailAsync(session.Id)).Value!.Exercises);
    }

    [Fact]
    public async Task SaveSet_RejectsInvalidValues()
    {
        await using var f = await Setup();
        var session = (await f.Sessions.StartAsync(f.DayId, "Día A")).Value!;
        var set = (await f.Sessions.GetDetailAsync(session.Id)).Value!.Exercises[0].Sets[0];
        set.Reps = -1;
        Assert.False((await f.Sessions.SaveSetAsync(set)).IsSuccess);
        set.Reps = 5; set.Rpe = 11;
        Assert.False((await f.Sessions.SaveSetAsync(set)).IsSuccess);
    }

    [Fact]
    public async Task ActiveSession_SurvivesReopeningDatabase_WithRestEnd()
    {
        var t = new TempDatabase();
        var path = t.Path;
        var repo = new SessionRepository(t.Db, t.Clock);
        var session = (await repo.StartAsync(null, "Libre")).Value!;
        var restEnd = t.Clock.UtcNow.AddSeconds(90);
        await repo.SetRestEndAsync(session.Id, restEnd);
        await t.Db.DisposeAsync();

        var reopened = new AppDatabase(path, new FixedKeyProvider("clave-de-prueba"));
        var active = (await new SessionRepository(reopened, t.Clock).GetActiveAsync()).Value!;
        Assert.Equal(session.Id, active.Id);
        Assert.Equal(restEnd, active.RestEndsAt);
        await reopened.DisposeAsync();
        await t.DisposeAsync();
    }

    [Fact]
    public async Task ListFinishedSince_OnlyFinishedInRange_OldestFirst()
    {
        await using var f = await Setup();
        var since = f.T.Clock.UtcNow;
        var first = (await f.Sessions.StartAsync(f.DayId, "Día A")).Value!;
        await DoAllSets(f.Sessions, first.Id, 50, 10, f.T.Clock);
        await f.Sessions.FinishAsync(first.Id, "");
        f.T.Clock.Advance(TimeSpan.FromDays(1));
        var second = (await f.Sessions.StartAsync(f.DayId, "Día A")).Value!;
        await DoAllSets(f.Sessions, second.Id, 60, 10, f.T.Clock);
        await f.Sessions.FinishAsync(second.Id, "");
        f.T.Clock.Advance(TimeSpan.FromDays(1));
        await f.Sessions.StartAsync(null, "En curso");

        var all = (await f.Sessions.ListFinishedSinceAsync(since)).Value!;
        Assert.Equal([first.Id, second.Id], all.Select(s => s.Id));
        Assert.Equal(5 * 500.0, all[0].VolumeKg);
        var recent = (await f.Sessions.ListFinishedSinceAsync(since.AddHours(12))).Value!;
        Assert.Equal([second.Id], recent.Select(s => s.Id));
    }

    [Fact]
    public async Task Discard_CascadesToTrash_AndRestoreBringsItBack()
    {
        await using var f = await Setup();
        var session = (await f.Sessions.StartAsync(f.DayId, "Día A")).Value!;
        await DoAllSets(f.Sessions, session.Id, 50, 10, f.T.Clock);
        f.T.Clock.Advance(TimeSpan.FromMinutes(1));

        Assert.True((await f.Sessions.DiscardAsync(session.Id)).IsSuccess);
        Assert.Null((await f.Sessions.GetActiveAsync()).Value);
        Assert.False((await f.Sessions.GetDetailAsync(session.Id)).IsSuccess);

        Assert.True((await f.Sessions.RestoreAsync(session.Id)).IsSuccess);
        var detail = (await f.Sessions.GetDetailAsync(session.Id)).Value!;
        Assert.Equal(2 + 3, detail.Exercises.Sum(e => e.Sets.Count));
    }
}

internal static class RoutineTestExtensions
{
    /// <summary>Guarda un RoutineExercise editado (el VM lo hace con el repositorio genérico).</summary>
    public static async Task SaveExerciseForTest(this RoutineRepository _, TempDatabase t, RoutineExercise item) =>
        Assert.True((await new SqliteRepository<RoutineExercise>(t.Db, t.Clock).SaveAsync(item)).IsSuccess);
}
