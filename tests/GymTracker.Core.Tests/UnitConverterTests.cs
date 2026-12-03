using GymTracker.Core.Units;

namespace GymTracker.Core.Tests;

public class UnitConverterTests
{
    [Theory]
    [InlineData(1, 0.45359237)]
    [InlineData(100, 45.359237)]
    public void LbToKg_UsesExactFactor(double lb, double kg) =>
        Assert.Equal(kg, UnitConverter.LbToKg(lb), 9);

    [Fact]
    public void Mass_RoundTrip_IsLossless()
    {
        var kg = UnitConverter.MassToSi(UnitConverter.MassFromSi(72.5, UnitSystem.Imperial), UnitSystem.Imperial);
        Assert.Equal(72.5, kg, 9);
    }

    [Fact]
    public void Metric_IsIdentity()
    {
        Assert.Equal(80, UnitConverter.MassToSi(80, UnitSystem.Metric));
        Assert.Equal(170, UnitConverter.LengthFromSi(170, UnitSystem.Metric));
    }

    [Fact]
    public void InchToCm_UsesExactFactor() => Assert.Equal(25.4, UnitConverter.InchToCm(10), 9);

    [Fact]
    public void UnitLabels_FollowSystem()
    {
        Assert.Equal("lb", UnitConverter.MassUnit(UnitSystem.Imperial));
        Assert.Equal("cm", UnitConverter.LengthUnit(UnitSystem.Metric));
    }
}
