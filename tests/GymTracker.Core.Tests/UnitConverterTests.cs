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
    public void Mass_RoundTrip_IsLossless() =>
        Assert.Equal(72.5, UnitConverter.MassToSi(UnitConverter.MassFromSi(72.5, MassUnit.Lb), MassUnit.Lb), 9);

    [Fact]
    public void Kg_And_Cm_AreIdentity()
    {
        Assert.Equal(80, UnitConverter.MassToSi(80, MassUnit.Kg));
        Assert.Equal(90, UnitConverter.LengthFromSi(90, LengthUnit.Cm));
    }

    [Fact]
    public void InchToCm_UsesExactFactor() => Assert.Equal(25.4, UnitConverter.InchToCm(10), 9);

    [Theory]
    [InlineData(165, 5, 5.0)]     // 64,96 in → 5′ 5″
    [InlineData(182.88, 6, 0.0)]  // exactamente 6 pies
    [InlineData(182.8, 6, 0.0)]   // 71,97 in redondea a 72 → 6′ 0″, no 5′ 12″
    public void CmToFeetInches(double cm, int feet, double inches)
    {
        var (f, i) = UnitConverter.CmToFeetInches(cm);
        Assert.Equal(feet, f);
        Assert.Equal(inches, i, 1);
    }

    [Fact]
    public void FeetInches_RoundTrip() =>
        Assert.Equal(167.64, UnitConverter.FeetInchesToCm(5, 6), 2);

    [Fact]
    public void FormatHeight_FollowsUnit()
    {
        Assert.Equal("165 cm", UnitConverter.FormatHeight(165, HeightUnit.Cm));
        Assert.Equal("5′ 5″", UnitConverter.FormatHeight(165, HeightUnit.FeetInches));
    }
}
