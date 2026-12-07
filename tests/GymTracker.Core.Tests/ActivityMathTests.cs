using GymTracker.Core.Activity;
using GymTracker.Core.Entities;
using GymTracker.Core.Units;

namespace GymTracker.Core.Tests;

public class ActivityMathTests
{
    [Fact]
    public void Distance_FromStepsAndHeight()
    {
        Assert.Equal(10000 * 1.65 * 0.414, ActivityMath.EstimateDistanceM(10000, 165), 3);
        Assert.Equal(7000, ActivityMath.EstimateDistanceM(10000, null), 3);
    }

    [Fact]
    public void Streak_CountsBackFromTodayOrYesterday()
    {
        var today = new DateTime(2026, 12, 10);
        DailyActivity D(int ago, long steps) => new() { Day = today.AddDays(-ago), Steps = steps };
        // Hoy aún no llega: cuenta desde ayer.
        Assert.Equal(3, ActivityMath.Streak([D(0, 2000), D(1, 9000), D(2, 8000), D(3, 8500), D(4, 100)], 8000, today));
        Assert.Equal(4, ActivityMath.Streak([D(0, 8000), D(1, 9000), D(2, 8000), D(3, 8500)], 8000, today));
        Assert.Equal(0, ActivityMath.Streak([D(2, 9000)], 8000, today));
    }

    [Fact]
    public void Miles() => Assert.Equal(1, UnitConverter.DistanceFromMeters(1609.344, DistanceUnit.Mi), 6);
}
