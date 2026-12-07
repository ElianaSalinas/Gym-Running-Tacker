using GymTracker.Core.Entities;
using GymTracker.Core.Nutrition;

namespace GymTracker.Core.Tests;

public class NutritionMathTests
{
    [Fact]
    public void Units_LiquidHasMl_SolidHasApproxHouseholdMeasures()
    {
        var milk = NutritionMath.UnitsFor(new Food { IsLiquid = true }, []);
        Assert.Equal(["ml", "l"], milk.Take(2).Select(u => u.Label));
        Assert.All(milk, u => Assert.False(u.Approximate));

        var rice = NutritionMath.UnitsFor(new Food(), [new FoodServing { Label = "taza", Grams = 185 }]);
        Assert.Equal(185, rice.Single(u => u.Label.StartsWith("taza")).Grams);
        Assert.True(rice.Single(u => u.Label.StartsWith("cucharada ")).Approximate);
    }

    [Theory]
    [InlineData(8, Meal.Breakfast)]
    [InlineData(13, Meal.Lunch)]
    [InlineData(17, Meal.Snack)]
    [InlineData(21, Meal.Dinner)]
    public void MealForTime(int hour, Meal expected) => Assert.Equal(expected, NutritionMath.MealForTime(TimeSpan.FromHours(hour)));

    [Fact]
    public void Tdee_MifflinStJeor()
    {
        // Mujer, 60 kg, 165 cm, 30 años: BMR = 600 + 1031,25 − 150 − 161 = 1320,25; × 1,55
        Assert.Equal(1320.25 * 1.55, NutritionMath.EstimateTdee(60, 165, 30, Sex.Female, ActivityLevel.Moderate)!.Value, 3);
        Assert.Null(NutritionMath.EstimateTdee(0, 165, 30, Sex.Female, ActivityLevel.Moderate));
    }

    [Fact]
    public void SuggestMacros_AddsUpToKcal()
    {
        var (p, c, f) = NutritionMath.SuggestMacros(2000, 60);
        Assert.Equal(108, p);
        Assert.Equal(56, f);
        Assert.InRange(p * 4 + c * 4 + f * 9, 1990, 2010);
    }

    [Fact]
    public void Totals_KeepOptionalNullWhenNoneKnown()
    {
        var total = NutritionMath.Total([
            new FoodLog { Kcal = 100, Protein = 5, Fiber = 2 },
            new FoodLog { Kcal = 50, Protein = 1 },
        ]);
        Assert.Equal((150.0, 6.0, 2.0), (total.Kcal, total.Protein, total.Fiber!.Value));
        Assert.Null(total.Sugar);
    }
}
