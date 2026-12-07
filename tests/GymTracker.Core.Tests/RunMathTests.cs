using GymTracker.Core.Running;
using GymTracker.Core.Units;

namespace GymTracker.Core.Tests;

public class RunMathTests
{
    private static readonly DateTime T0 = new(2026, 12, 6, 8, 0, 0, DateTimeKind.Utc);
    private const double MetersPerDegree = 6_371_000 * Math.PI / 180;

    /// <summary>Corre hacia el norte a velocidad constante, un punto por segundo.</summary>
    private static List<GeoSample> Straight(int seconds, double speed, int segment = 0, double startLat = 40, int startSecond = 0, double? alt = null)
    {
        var list = new List<GeoSample>();
        for (var i = 0; i <= seconds; i++)
            list.Add(new GeoSample(T0.AddSeconds(startSecond + i), startLat + i * speed / MetersPerDegree, -3.7, alt, 5, segment));
        return list;
    }

    [Fact]
    public void Distance_OneDegreeOfLatitude()
    {
        Assert.Equal(MetersPerDegree, RunMath.DistanceM(40, -3.7, 41, -3.7), 0.5);
    }

    [Fact]
    public void Compute_SteadyRun_DistanceMovingTimeAndSplits()
    {
        var stats = RunMath.Compute(Straight(400, 3));
        Assert.Equal(1200, stats.DistanceM, 1);
        Assert.Equal(400, stats.MovingSeconds, 3);
        var split = Assert.Single(stats.Splits);
        Assert.Equal(1000 / 3.0, split.Seconds, 1);
        Assert.Equal("5:33", RunMath.FormatPace(RunMath.Pace(stats.MovingSeconds, stats.DistanceM)));
    }

    [Fact]
    public void Compute_IgnoresJumpsInaccuracyAndStandingStill()
    {
        var run = Straight(100, 3);
        var last = run[^1];
        // Parada de 60 s con temblor de 1 m: no suma distancia ni tiempo en movimiento.
        for (var i = 1; i <= 60; i++)
            run.Add(last with { TimeUtc = last.TimeUtc.AddSeconds(i), Lat = last.Lat + (i % 2) / MetersPerDegree });
        // Un salto de 2 km y una lectura de 80 m de error: se descartan.
        run.Add(last with { TimeUtc = last.TimeUtc.AddSeconds(61), Lat = last.Lat + 2000 / MetersPerDegree });
        run.Add(last with { TimeUtc = last.TimeUtc.AddSeconds(62), Lat = last.Lat + 50 / MetersPerDegree, Accuracy = 80 });

        var stats = RunMath.Compute(run);
        Assert.Equal(300, stats.DistanceM, 1);
        Assert.Equal(100, stats.MovingSeconds, 3);
    }

    [Fact]
    public void Compute_PauseStartsNewSegmentWithoutJoining()
    {
        var first = Straight(100, 3);
        var second = Straight(100, 3, segment: 1, startLat: 40.01, startSecond: 300); // ~800 m más allá
        var stats = RunMath.Compute(first.Concat(second));
        Assert.Equal(600, stats.DistanceM, 1);
        Assert.Equal(2, RunMath.Shape(first.Concat(second).ToList(), 100, 100, 10).Count);
    }

    [Fact]
    public void Elevation_CountsOnlyClimbsAboveNoise()
    {
        var run = Straight(20, 3).Select((s, i) => s with { Altitude = 100 + (i < 10 ? i % 2 * 2 : (i - 10) * 1.5) }).ToList();
        var stats = RunMath.Compute(run);
        Assert.InRange(stats.ElevationGainM, 12, 15); // el ruido de ±2 m no suma; la subida de 15 m casi entera
    }

    [Fact]
    public void Formatting_AndCadence()
    {
        Assert.Equal("1:02:03", RunMath.FormatDuration(3723));
        Assert.Equal("12:03", RunMath.FormatDuration(723));
        Assert.Equal("—", RunMath.FormatPace(null));
        Assert.Equal(170, RunMath.Cadence(1700, 600));
        Assert.Equal(1609.344 / 3, RunMath.Pace(1609.344 / 3, 1609.344, DistanceUnit.Mi)!.Value * 1, 3);
    }

    [Fact]
    public void Shape_FitsBoxWithoutDistortion()
    {
        var run = Straight(100, 3); // línea vertical
        var shape = RunMath.Shape(run, 200, 100, 10).Single();
        Assert.All(shape, p => Assert.Equal(100, p.X, 1)); // centrada en horizontal
        Assert.Equal(90, shape[0].Y, 1);  // empieza abajo (sur)
        Assert.Equal(10, shape[^1].Y, 1); // termina arriba (norte)
    }
}
