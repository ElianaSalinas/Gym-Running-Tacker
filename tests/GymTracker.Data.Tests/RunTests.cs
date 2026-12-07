using GymTracker.Core.Entities;
using GymTracker.Core.Running;
using GymTracker.Data.Running;

namespace GymTracker.Data.Tests;

public class RunTests
{
    private const double MetersPerDegree = 6_371_000 * Math.PI / 180;

    private static List<GeoSample> Points(DateTime t0, int from, int count, int segment = 0) =>
        Enumerable.Range(from, count)
            .Select(i => new GeoSample(t0.AddSeconds(i), 40 + i * 3 / MetersPerDegree, -3.7, 650, 5, segment))
            .ToList();

    [Fact]
    public async Task Start_Append_Finish_RecomputesFromPoints()
    {
        await using var t = new TempDatabase();
        var repo = new RunRepository(t.Db, t.Clock);
        var run = (await repo.StartAsync("")).Value!;
        Assert.Equal("Carrera", run.Name);
        Assert.False((await repo.StartAsync("Otra")).IsSuccess); // solo una a la vez

        var t0 = t.Clock.UtcNow;
        run.DistanceM = 1; // cifra en vivo provisional
        await repo.AppendAsync(run, Points(t0, 0, 101));
        await repo.AppendAsync(run, Points(t0, 101, 100));
        Assert.Equal(run.Id, (await repo.GetActiveAsync()).Value!.Id);
        Assert.Equal(201, (await repo.GetPointsAsync(run.Id)).Value!.Count);

        t.Clock.Advance(TimeSpan.FromMinutes(4));
        var done = (await repo.FinishAsync(run.Id)).Value!;
        Assert.Equal(RunStatus.Finished, done.Status);
        Assert.Equal(600, done.DistanceM, 1);
        Assert.Equal(200, done.MovingSeconds, 3);
        Assert.Null((await repo.GetActiveAsync()).Value);
        Assert.Single((await repo.ListFinishedAsync()).Value!);
        Assert.Single((await repo.ListFinishedSinceAsync(t0.AddHours(-1))).Value!);
        Assert.Empty((await repo.ListFinishedSinceAsync(t0.AddHours(1))).Value!);
    }

    [Fact]
    public async Task Delete_SendsPointsToTrash_AndRestoreBringsThemBack()
    {
        await using var t = new TempDatabase();
        var repo = new RunRepository(t.Db, t.Clock);
        var run = (await repo.StartAsync("Parque")).Value!;
        await repo.AppendAsync(run, Points(t.Clock.UtcNow, 0, 10));
        await repo.FinishAsync(run.Id);

        t.Clock.Advance(TimeSpan.FromMinutes(1));
        await repo.DeleteAsync(run.Id);
        Assert.Empty((await repo.ListFinishedAsync()).Value!);
        Assert.Empty((await repo.GetPointsAsync(run.Id)).Value!);

        await repo.RestoreAsync(run.Id);
        Assert.Equal(10, (await repo.GetPointsAsync(run.Id)).Value!.Count);
    }

    [Fact]
    public async Task Treadmill_SavesIntervals_ComputesTotals_AndReplacesOnEdit()
    {
        await using var t = new TempDatabase();
        var repo = new RunRepository(t.Db, t.Clock);
        var start = t.Clock.UtcNow.AddHours(-2);
        var run = new RunSession { Name = "", StartedAt = start };
        // 5 min a 6 km/h, 20 min a 10 km/h, 5 min a 6 km/h.
        RunInterval I(double min, double kmh) => new() { Seconds = min * 60, DistanceM = kmh * 1000 * min / 60 };
        var saved = (await repo.SaveTreadmillAsync(run, [I(5, 6), I(20, 10), I(5, 6)])).Value!;
        Assert.Equal(RunKind.Treadmill, saved.Kind);
        Assert.Equal(RunStatus.Finished, saved.Status);
        Assert.Equal("Caminadora", saved.Name);
        Assert.Equal(1800, saved.MovingSeconds, 3);
        Assert.Equal(4333.3, saved.DistanceM, 1);
        Assert.Equal(start.AddMinutes(30), saved.EndedAt);
        Assert.Single((await repo.ListFinishedAsync()).Value!);
        Assert.Null((await repo.GetActiveAsync()).Value); // no bloquea empezar una carrera con GPS

        var intervals = (await repo.GetIntervalsAsync(run.Id)).Value!;
        Assert.Equal([300d, 1200, 300], intervals.Select(i => i.Seconds));

        // Editar: se reemplazan los tramos.
        var edited = await repo.SaveTreadmillAsync(saved, [I(30, 8)]);
        Assert.True(edited.IsSuccess, edited.Error);
        Assert.Single((await repo.GetIntervalsAsync(run.Id)).Value!);
        Assert.Equal(4000, (await repo.GetAsync(run.Id)).Value!.DistanceM, 1);

        Assert.False((await repo.SaveTreadmillAsync(new RunSession { StartedAt = start }, [])).IsSuccess);

        t.Clock.Advance(TimeSpan.FromMinutes(1)); // la papelera distingue por la hora del borrado
        await repo.DeleteAsync(run.Id);
        Assert.Empty((await repo.GetIntervalsAsync(run.Id)).Value!);
        await repo.RestoreAsync(run.Id);
        Assert.Single((await repo.GetIntervalsAsync(run.Id)).Value!);
    }
}
