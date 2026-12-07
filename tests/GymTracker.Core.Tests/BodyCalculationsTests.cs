using GymTracker.Core.Body;
using GymTracker.Core.Entities;
using GymTracker.Core.Units;

namespace GymTracker.Core.Tests;

public class BodyCalculationsTests
{
    private static DateOnly D(int day) => new(2026, 12, day);

    [Fact]
    public void Bmi_IsKgOverMetersSquared() =>
        Assert.Equal(22.04, BodyCalculations.Bmi(60, 165)!.Value, 2);

    [Theory]
    [InlineData(null, 165.0)]
    [InlineData(60.0, null)]
    [InlineData(0.0, 165.0)]
    public void Bmi_NullWhenDataMissing(double? kg, double? cm) => Assert.Null(BodyCalculations.Bmi(kg, cm));

    [Theory]
    [InlineData(18.4, "bajo peso")]
    [InlineData(18.5, "rango normal")]
    [InlineData(25, "sobrepeso")]
    [InlineData(30, "obesidad")]
    public void BmiCategory_UsesWhoCutoffs(double bmi, string label) => Assert.Equal(label, BodyCalculations.BmiCategory(bmi));

    [Fact]
    public void DailyLast_KeepsLastSampleOfEachDay()
    {
        var daily = BodyCalculations.DailyLast([
            (new DateTime(2026, 12, 1, 7, 0, 0), 60.0),
            (new DateTime(2026, 12, 1, 21, 0, 0), 61.0),
            (new DateTime(2026, 12, 2, 7, 0, 0), 59.5),
        ]);
        Assert.Equal([new DailyPoint(D(1), 61), new DailyPoint(D(2), 59.5)], daily);
    }

    [Fact]
    public void MovingAverage_IgnoresMissingDays_AndDropsOldOnes()
    {
        IReadOnlyList<DailyPoint> daily = [new(D(1), 60), new(D(3), 62), new(D(8), 64)];
        var avg = BodyCalculations.MovingAverage(daily, 7);

        Assert.Equal(60, avg[0].Value);
        Assert.Equal(61, avg[1].Value);
        Assert.Equal(63, avg[2].Value); // día 8: ventana 2–8 → días 3 y 8
    }

    [Fact]
    public void ChangeOver_ComparesWithClosestEarlierDay()
    {
        IReadOnlyList<DailyPoint> daily = [new(D(1), 62), new(D(4), 61), new(D(10), 60)];
        // Último: día 10. Hace 7 días = día 3; el dato más cercano sin pasar esa fecha es el día 1 (62).
        Assert.Equal(-2, BodyCalculations.ChangeOver(daily, 7));
    }

    [Fact]
    public void ChangeOver_NullWithoutOldEnoughData()
    {
        IReadOnlyList<DailyPoint> daily = [new(D(5), 62), new(D(6), 61)];
        Assert.Null(BodyCalculations.ChangeOver(daily, 7));
    }

    [Fact]
    public void MetricUnits_UseEachUnitSeparately()
    {
        var profile = new UserProfile { WeightUnit = MassUnit.Lb, MeasureUnit = LengthUnit.Cm };
        var weight = new MeasurementType { Kind = MeasurementKind.Mass };
        var waist = new MeasurementType { Kind = MeasurementKind.Length };

        Assert.Equal("lb", MetricUnits.Label(weight, profile));
        Assert.Equal("cm", MetricUnits.Label(waist, profile));
        Assert.Equal(45.359237, MetricUnits.ToSi(weight, 100, profile), 6);
        Assert.Equal(80, MetricUnits.ToSi(waist, 80, profile));
    }

    [Fact]
    public void Catalog_IdsAreStable()
    {
        Assert.Equal(MeasurementCatalog.IdFor("weight"), MeasurementCatalog.WeightId);
        Assert.Equal(MeasurementCatalog.BuiltIn.Count, MeasurementCatalog.BuiltIn.Select(b => MeasurementCatalog.IdFor(b.Key)).Distinct().Count());
    }
}
