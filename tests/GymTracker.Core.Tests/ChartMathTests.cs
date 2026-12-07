using GymTracker.Core.Body;
using GymTracker.Core.Progress;

namespace GymTracker.Core.Tests;

public class ChartMathTests
{
    private static readonly DateOnly Today = new(2026, 12, 6);

    private static DailyPoint P(int daysAgo, double value) => new(Today.AddDays(-daysAgo), value);

    [Fact]
    public void Ranges_EndToday_AndPreviousIsContiguous()
    {
        Assert.Equal((new DateOnly(2026, 11, 30), Today), ChartMath.Range(ChartPeriod.Week, Today));
        Assert.Equal((new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 29)), ChartMath.PreviousRange(ChartPeriod.Week, Today));
        Assert.Equal(Today.AddDays(-364), ChartMath.Range(ChartPeriod.Year, Today).From);
    }

    [Fact]
    public void Points_DailyInWeek_SkipsOutOfRangeAndEmptyDays()
    {
        var daily = new[] { P(8, 1), P(5, 2), P(0, 3) };
        var points = ChartMath.Points(daily, ChartPeriod.Week, Today, ChartAggregate.Sum);
        Assert.Equal([2.0, 3.0], points.Select(p => p.Value));
        Assert.All(points, p => Assert.Equal(p.Start, p.End));
    }

    [Fact]
    public void Points_YearGroupsWeeksEndingToday()
    {
        var daily = new[] { P(0, 100), P(6, 200), P(7, 1000), P(13, 3000), P(400, 5) };
        var sum = ChartMath.Points(daily, ChartPeriod.Year, Today, ChartAggregate.Sum);
        Assert.Equal([4000.0, 300.0], sum.Select(p => p.Value));
        Assert.Equal((Today.AddDays(-13), Today.AddDays(-7)), (sum[0].Start, sum[0].End));
        Assert.Equal((Today.AddDays(-6), Today), (sum[1].Start, sum[1].End));

        var avg = ChartMath.Points(daily, ChartPeriod.Year, Today, ChartAggregate.Average);
        Assert.Equal([2000.0, 150.0], avg.Select(p => p.Value));
    }

    [Fact]
    public void Stats_AverageIgnoresEmptyDays_AndPercentChange()
    {
        var daily = new[] { P(1, 8000), P(3, 10000), P(9, 6000) };
        var (from, to) = ChartMath.Range(ChartPeriod.Week, Today);
        Assert.Equal(9000, ChartMath.Average(daily, from, to));
        Assert.Equal(18000, ChartMath.Total(daily, from, to));
        Assert.Equal(1, ChartMath.DaysAtOrAbove(daily, from, to, 9000));
        var (pf, pt) = ChartMath.PreviousRange(ChartPeriod.Week, Today);
        Assert.Equal(50, ChartMath.PercentChange(ChartMath.Average(daily, from, to), ChartMath.Average(daily, pf, pt)));
        Assert.Null(ChartMath.PercentChange(5, null));
        Assert.Null(ChartMath.Average([], from, to));
    }
}
