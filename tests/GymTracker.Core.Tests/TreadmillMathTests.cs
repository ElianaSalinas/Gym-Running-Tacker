using GymTracker.Core.Running;
using GymTracker.Core.Units;

namespace GymTracker.Core.Tests;

public class TreadmillMathTests
{
    [Theory]
    [InlineData("25", 1500)]
    [InlineData("5:30", 330)]
    [InlineData("1:05:00", 3900)]
    [InlineData("2,5", 150)]
    [InlineData("2.5", 150)]
    [InlineData(" 10 ", 600)]
    public void ParseDuration_Accepts(string text, double seconds) =>
        Assert.Equal(seconds, TreadmillMath.ParseDuration(text));

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("abc")]
    [InlineData("5:75")]
    [InlineData("-3")]
    [InlineData("1:2:3:4")]
    public void ParseDuration_Rejects(string text) => Assert.Null(TreadmillMath.ParseDuration(text));

    [Fact]
    public void DistanceM_FromSpeedPaceOrDistance()
    {
        Assert.Equal(1000, TreadmillMath.DistanceM(IntervalInput.Speed, 600, "6", DistanceUnit.Km)!.Value, 6);
        Assert.Equal(1000, TreadmillMath.DistanceM(IntervalInput.Speed, 600, "6,0", DistanceUnit.Km)!.Value, 6);
        Assert.Equal(2000, TreadmillMath.DistanceM(IntervalInput.Pace, 600, "5:00", DistanceUnit.Km)!.Value, 6);
        Assert.Equal(1609.344, TreadmillMath.DistanceM(IntervalInput.Speed, 600, "6", DistanceUnit.Mi)!.Value, 3);
        Assert.Equal(3500, TreadmillMath.DistanceM(IntervalInput.Distance, 600, "3,5", DistanceUnit.Km)!.Value, 6);
        Assert.Null(TreadmillMath.DistanceM(IntervalInput.Speed, 600, "", DistanceUnit.Km));
        Assert.Null(TreadmillMath.DistanceM(IntervalInput.Speed, 0, "8", DistanceUnit.Km));
        Assert.Null(TreadmillMath.DistanceM(IntervalInput.Pace, 600, "0:30", DistanceUnit.Km)); // ritmo imposible
    }

    [Fact]
    public void Totals_And_Texts()
    {
        TreadmillTramo[] tramos = [new(300, 500), new(1200, 3333.33), new(300, 500)];
        Assert.Equal(1800, TreadmillMath.TotalSeconds(tramos));
        Assert.Equal(4333.33, TreadmillMath.TotalMeters(tramos), 2);
        Assert.Equal(10, TreadmillMath.Speed(1200, 3333.333, DistanceUnit.Km)!.Value, 3);
        Assert.Equal("25:00", TreadmillMath.DurationText(1500));
        Assert.Equal("1:05:00", TreadmillMath.DurationText(3900));
        Assert.Equal("5:00", TreadmillMath.ValueText(IntervalInput.Pace, 600, 2000, DistanceUnit.Km));
    }
}
