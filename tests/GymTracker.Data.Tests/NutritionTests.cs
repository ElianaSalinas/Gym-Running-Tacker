using GymTracker.Core.Entities;
using GymTracker.Core.Nutrition;
using GymTracker.Data.Nutrition;

namespace GymTracker.Data.Tests;

public class NutritionTests
{
    private static readonly DateTime Today = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Local);

    private static Food Oats() => new() { Name = "Avena", Kcal100 = 380, Protein100 = 13, Carbs100 = 60, Fat100 = 7, Fiber100 = 10 };

    [Fact]
    public async Task LogFood_SnapshotStaysWhenFoodChanges()
    {
        await using var t = new TempDatabase();
        var repo = new NutritionRepository(t.Db, t.Clock);
        var oats = (await repo.SaveFoodAsync(Oats(), [new FoodServing { Label = "taza", Grams = 80 }])).Value!;
        var servings = (await repo.ServingsAsync(oats.Id)).Value!;
        var cup = NutritionMath.UnitsFor(oats, servings).Single(u => u.Label.StartsWith("taza"));
        Assert.Equal(80, cup.Grams);

        var log = new FoodLog { Day = Today, Meal = Meal.Breakfast };
        NutritionMath.Fill(log, oats, 1.5, cup);
        Assert.True((await repo.SaveLogAsync(log)).IsSuccess);

        oats.Kcal100 = 999 / 2; // corregir el alimento
        await repo.SaveFoodAsync(oats);

        var day = (await repo.GetDayAsync(Today.AddHours(15))).Value!;
        var line = day.Logs.Single();
        Assert.Equal(120, line.Grams);
        Assert.Equal(456, line.Kcal, 3);
        Assert.Equal(12, line.Fiber!.Value, 3);
    }

    [Fact]
    public async Task ManualFood_IsValidated()
    {
        await using var t = new TempDatabase();
        var repo = new NutritionRepository(t.Db, t.Clock);
        var bad = Oats();
        bad.Protein100 = 60; bad.Carbs100 = 60;
        Assert.False((await repo.SaveFoodAsync(bad)).IsSuccess);
        Assert.False((await repo.SaveFoodAsync(new Food { Name = " " })).IsSuccess);
    }

    [Fact]
    public async Task RemoteFood_IsNotDuplicated()
    {
        await using var t = new TempDatabase();
        var repo = new NutritionRepository(t.Db, t.Clock);
        var first = (await repo.SaveFoodAsync(new Food { Name = "Banana", Source = FoodSource.Usda, SourceId = "173944", Kcal100 = 89 })).Value!;
        var again = (await repo.SaveFoodAsync(new Food { Name = "Banana", Source = FoodSource.Usda, SourceId = "173944", Kcal100 = 89 })).Value!;
        Assert.Equal(first.Id, again.Id);
        Assert.Single((await repo.SearchLocalAsync("banana")).Value!);
    }

    [Fact]
    public async Task Search_AndFrequent_OrderByUse()
    {
        await using var t = new TempDatabase();
        var repo = new NutritionRepository(t.Db, t.Clock);
        var milk = (await repo.SaveFoodAsync(new Food { Name = "Leche entera", Brand = "Granja", IsLiquid = true, Kcal100 = 62, Protein100 = 3.2, Carbs100 = 4.7, Fat100 = 3.4 })).Value!;
        var oats = (await repo.SaveFoodAsync(Oats())).Value!;
        await repo.SaveFoodAsync(new Food { Name = "Leche de avena", Kcal100 = 45, Carbs100 = 7, Fat100 = 1.5, Protein100 = 1 });

        for (var i = 0; i < 2; i++)
        {
            var l = new FoodLog { Day = Today, Meal = Meal.Breakfast };
            NutritionMath.Fill(l, milk, 200, new FoodUnit("ml", 1));
            await repo.SaveLogAsync(l);
        }
        var o = new FoodLog { Day = Today, Meal = Meal.Breakfast };
        NutritionMath.Fill(o, oats, 50, new FoodUnit("g", 1));
        await repo.SaveLogAsync(o);

        Assert.Equal(["Leche entera", "Leche de avena"], (await repo.SearchLocalAsync("leche")).Value!.Select(h => h.Food.Name));
        Assert.Equal(["Leche de avena"], (await repo.SearchLocalAsync("avena leche")).Value!.Select(h => h.Food.Name));
        Assert.Single((await repo.SearchLocalAsync("granja")).Value!);
        Assert.Equal([2, 1], (await repo.FrequentAsync()).Value!.Select(h => h.TimesLogged));
    }

    [Fact]
    public async Task CopyMeal_FromYesterday_AndDeleteLine()
    {
        await using var t = new TempDatabase();
        var repo = new NutritionRepository(t.Db, t.Clock);
        var oats = (await repo.SaveFoodAsync(Oats())).Value!;
        var yesterday = Today.AddDays(-1);
        foreach (var grams in new[] { 40.0, 60.0 })
        {
            var l = new FoodLog { Day = yesterday, Meal = Meal.Breakfast };
            NutritionMath.Fill(l, oats, grams, new FoodUnit("g", 1));
            await repo.SaveLogAsync(l);
        }

        Assert.Equal(2, (await repo.CopyMealAsync(yesterday, Meal.Breakfast, Today, Meal.Breakfast)).Value);
        var day = (await repo.GetDayAsync(Today)).Value!;
        Assert.Equal(380, NutritionMath.Total(day.Logs).Kcal, 3);

        await repo.DeleteLogAsync(day.Logs[0].Id);
        Assert.Single((await repo.GetDayAsync(Today)).Value!.Logs);
        Assert.Equal(2, (await repo.GetDayAsync(yesterday)).Value!.Logs.Count);
    }

    [Fact]
    public async Task Water_AddAndUndo()
    {
        await using var t = new TempDatabase();
        var repo = new NutritionRepository(t.Db, t.Clock);
        await repo.AddWaterAsync(Today, 250);
        t.Clock.Advance(TimeSpan.FromMinutes(5));
        await repo.AddWaterAsync(Today, 500);
        Assert.False((await repo.AddWaterAsync(Today, 0)).IsSuccess);

        Assert.True((await repo.UndoWaterAsync(Today)).IsSuccess);
        var water = (await repo.GetDayAsync(Today)).Value!.Water;
        Assert.Equal(250, water.Sum(w => w.Ml));
        Assert.False((await repo.UndoWaterAsync(Today.AddDays(1))).IsSuccess);
    }

    [Fact]
    public async Task Goals_KeepHistoryByDate()
    {
        await using var t = new TempDatabase();
        var repo = new NutritionRepository(t.Db, t.Clock);
        Assert.Equal(2000, (await repo.CurrentGoalAsync(Today)).Value!.Kcal); // por defecto

        await repo.SaveGoalAsync(new NutritionGoal { EffectiveFrom = Today.AddDays(-10), Kcal = 1800 });
        await repo.SaveGoalAsync(new NutritionGoal { EffectiveFrom = Today, Kcal = 2100 });
        await repo.SaveGoalAsync(new NutritionGoal { EffectiveFrom = Today, Kcal = 2200 }); // mismo día: reemplaza
        Assert.False((await repo.SaveGoalAsync(new NutritionGoal { EffectiveFrom = Today, Kcal = 100 })).IsSuccess);

        Assert.Equal(1800, (await repo.CurrentGoalAsync(Today.AddDays(-1))).Value!.Kcal);
        Assert.Equal(2200, (await repo.CurrentGoalAsync(Today)).Value!.Kcal);
        Assert.Equal(2200, (await repo.GetDayAsync(Today.AddDays(3))).Value!.Goal.Kcal);
    }

    [Fact]
    public void ParseUsda_TakesKcalAndServing()
    {
        const string json = """
            {"foods":[
              {"fdcId":173944,"description":"Bananas, raw","dataType":"SR Legacy","foodNutrients":[
                {"nutrientId":1062,"unitName":"kJ","value":371},{"nutrientId":1008,"unitName":"KCAL","value":89},
                {"nutrientId":1003,"unitName":"G","value":1.09},{"nutrientId":1005,"unitName":"G","value":22.8},
                {"nutrientId":1004,"unitName":"G","value":0.33},{"nutrientId":1079,"unitName":"G","value":2.6}]},
              {"fdcId":1,"description":"PEANUT BUTTER","brandOwner":"ACME FOODS","gtinUpc":"0123","servingSize":32,"servingSizeUnit":"g",
               "householdServingFullText":"2 Tbsp","foodNutrients":[{"nutrientId":1008,"unitName":"KCAL","value":594},
               {"nutrientId":1093,"unitName":"MG","value":420}]},
              {"fdcId":2,"description":"Sin energía","foodNutrients":[]}
            ]}
            """;
        var list = UsdaFoodSource.Parse(json);
        Assert.Equal(2, list.Count);
        var banana = list[0].Food;
        Assert.Equal((89.0, 1.09, 22.8, 2.6), (banana.Kcal100, banana.Protein100, banana.Carbs100, banana.Fiber100!.Value));
        Assert.Equal(("173944", FoodSource.Usda), (banana.SourceId, banana.Source));
        var pb = list[1];
        Assert.Equal(("Peanut Butter", "Acme Foods", "0123"), (pb.Food.Name, pb.Food.Brand, pb.Food.Barcode));
        Assert.Equal(420, pb.Food.SodiumMg100);
        Assert.Equal(32, pb.Servings.Single().Grams);
    }

    [Fact]
    public void ParseOpenFoodFacts_ConvertsSodiumAndHandlesBrandArrays()
    {
        const string json = """
            {"hits":[
              {"code":"3017620422003","product_name":"Nutella","brands":["Ferrero"],"serving_quantity":15,
               "nutriments":{"energy-kcal_100g":539,"proteins_100g":6.3,"carbohydrates_100g":57.5,"fat_100g":30.9,"sugars_100g":56.3,"sodium_100g":0.0428}},
              {"code":"1","product_name":"Leche","brands":"Granja, Otra","serving_quantity":"250","serving_quantity_unit":"ml",
               "nutriments":{"energy-kcal_100g":"62","proteins_100g":3.2}},
              {"code":"2","product_name":"Sin kcal","nutriments":{"proteins_100g":1}}
            ]}
            """;
        var list = OpenFoodFactsSource.Parse(json);
        Assert.Equal(2, list.Count);
        var nutella = list[0].Food;
        Assert.Equal(("Nutella", "Ferrero", "3017620422003"), (nutella.Name, nutella.Brand, nutella.Barcode));
        Assert.Equal(42.8, nutella.SodiumMg100!.Value, 3);
        Assert.Equal(15, list[0].Servings.Single().Grams);
        var milk = list[1].Food;
        Assert.Equal(("Granja", true, 62.0), (milk.Brand, milk.IsLiquid, milk.Kcal100));
        Assert.Equal(250, list[1].Servings.Single().Grams);
    }

    [Fact]
    public async Task DailyKcal_SumsPerDay_AndSkipsDeleted()
    {
        await using var t = new TempDatabase();
        var repo = new NutritionRepository(t.Db, t.Clock);
        var oats = (await repo.SaveFoodAsync(Oats())).Value!;
        var grams = NutritionMath.UnitsFor(oats, []).First();
        async Task<FoodLog> Log(DateTime day, double g)
        {
            var log = new FoodLog { Day = day, Meal = Meal.Lunch };
            NutritionMath.Fill(log, oats, g, grams);
            return (await repo.SaveLogAsync(log)).Value!;
        }
        await Log(Today, 100);
        await Log(Today, 50);
        var gone = await Log(Today.AddDays(-1), 100);
        await repo.DeleteLogAsync(gone.Id);
        await Log(Today.AddDays(-3), 200);
        await Log(Today.AddDays(-10), 100); // fuera del rango

        var points = (await repo.DailyKcalAsync(Today.AddDays(-6), Today)).Value!;
        Assert.Equal([DateOnly.FromDateTime(Today.AddDays(-3)), DateOnly.FromDateTime(Today)], points.Select(p => p.Date));
        Assert.Equal([760.0, 570.0], points.Select(p => p.Value));
    }
}
