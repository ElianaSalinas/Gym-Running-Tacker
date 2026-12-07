using GymTracker.Core.Entities;

namespace GymTracker.Core.Nutrition;

public sealed record Macros(double Kcal, double Protein, double Carbs, double Fat, double? Fiber = null, double? Sugar = null, double? SodiumMg = null)
{
    public static readonly Macros Zero = new(0, 0, 0, 0);

    public static Macros operator +(Macros a, Macros b) => new(
        a.Kcal + b.Kcal, a.Protein + b.Protein, a.Carbs + b.Carbs, a.Fat + b.Fat,
        Add(a.Fiber, b.Fiber), Add(a.Sugar, b.Sugar), Add(a.SodiumMg, b.SodiumMg));

    private static double? Add(double? x, double? y) => x is null && y is null ? null : (x ?? 0) + (y ?? 0);
}

/// <summary>Unidad elegible al registrar un alimento y su equivalencia en gramos (o ml).</summary>
public sealed record FoodUnit(string Label, double Grams, bool Approximate = false);

public enum ActivityLevel { Sedentary, Light, Moderate, High, VeryHigh }

public static class NutritionMath
{
    public static readonly IReadOnlyList<Meal> Meals = [Meal.Breakfast, Meal.Lunch, Meal.Dinner, Meal.Snack];

    /// <summary>Clave de día del diario: fecha local a las 00:00, sin zona (así no se desplaza al guardar).</summary>
    public static DateTime DayKey(DateTime day) => DateTime.SpecifyKind(day.Date, DateTimeKind.Unspecified);

    public static string MealName(Meal meal) => meal switch
    {
        Meal.Breakfast => "Desayuno",
        Meal.Lunch => "Almuerzo",
        Meal.Dinner => "Cena",
        _ => "Meriendas",
    };

    /// <summary>Comida que toca según la hora local.</summary>
    public static Meal MealForTime(TimeSpan local) =>
        local.Hours < 11 ? Meal.Breakfast : local.Hours < 16 ? Meal.Lunch : local.Hours < 19 ? Meal.Snack : Meal.Dinner;

    public static Macros Scale(Food f, double grams)
    {
        var k = grams / 100.0;
        return new Macros(f.Kcal100 * k, f.Protein100 * k, f.Carbs100 * k, f.Fat100 * k,
            f.Fiber100 * k, f.Sugar100 * k, f.SodiumMg100 * k);
    }

    public static Macros Of(FoodLog l) => new(l.Kcal, l.Protein, l.Carbs, l.Fat, l.Fiber, l.Sugar, l.SodiumMg);

    public static Macros Total(IEnumerable<FoodLog> logs) => logs.Aggregate(Macros.Zero, (acc, l) => acc + Of(l));

    /// <summary>Rellena la línea del diario con la copia de valores (snapshot).</summary>
    public static void Fill(FoodLog log, Food food, double quantity, FoodUnit unit)
    {
        log.FoodId = food.Id;
        log.FoodName = string.IsNullOrWhiteSpace(food.Brand) ? food.Name : $"{food.Name} ({food.Brand})";
        log.Quantity = quantity;
        log.Unit = unit.Label;
        log.Grams = quantity * unit.Grams;
        var m = Scale(food, log.Grams);
        (log.Kcal, log.Protein, log.Carbs, log.Fat, log.Fiber, log.Sugar, log.SodiumMg) =
            (m.Kcal, m.Protein, m.Carbs, m.Fat, m.Fiber, m.Sugar, m.SodiumMg);
    }

    /// <summary>
    /// Unidades para un alimento (RF-05): g/kg o ml/l, sus porciones guardadas y medidas caseras
    /// (taza, cucharada, cucharadita). En sólidos sin porción propia, las caseras son aproximadas.
    /// </summary>
    public static IReadOnlyList<FoodUnit> UnitsFor(Food food, IEnumerable<FoodServing> servings)
    {
        var list = new List<FoodUnit>();
        if (food.IsLiquid) list.AddRange([new("ml", 1), new("l", 1000)]);
        else list.AddRange([new("g", 1), new("kg", 1000)]);
        foreach (var s in servings.Where(s => s.Grams > 0))
            list.Add(new($"{s.Label} ({Number(s.Grams)} {(food.IsLiquid ? "ml" : "g")})", s.Grams));

        bool Has(string word) => list.Any(u => u.Label.StartsWith(word, StringComparison.OrdinalIgnoreCase));
        var approx = !food.IsLiquid;
        if (!Has("taza")) list.Add(new(approx ? "taza (≈240 g)" : "taza (240 ml)", 240, approx));
        if (!Has("cucharada")) list.Add(new(approx ? "cucharada (≈15 g)" : "cucharada (15 ml)", 15, approx));
        if (!Has("cucharadita")) list.Add(new(approx ? "cucharadita (≈5 g)" : "cucharadita (5 ml)", 5, approx));
        return list;
    }

    /// <summary>Objetivo vigente en un día: el último con EffectiveFrom ≤ día.</summary>
    public static NutritionGoal GoalFor(IEnumerable<NutritionGoal> goals, DateTime day) =>
        goals.Where(g => g.EffectiveFrom.Date <= day.Date).OrderByDescending(g => g.EffectiveFrom).ThenByDescending(g => g.CreatedAt).FirstOrDefault()
        ?? new NutritionGoal { EffectiveFrom = DateTime.MinValue };

    /// <summary>
    /// Gasto diario estimado (Mifflin-St Jeor × factor de actividad). Null si faltan datos.
    /// Sin sexo indicado usa el promedio de las dos fórmulas.
    /// </summary>
    public static double? EstimateTdee(double weightKg, double heightCm, int ageYears, Sex sex, ActivityLevel activity)
    {
        if (weightKg <= 0 || heightCm <= 0 || ageYears <= 0) return null;
        var baseBmr = 10 * weightKg + 6.25 * heightCm - 5 * ageYears;
        var bmr = sex switch { Sex.Male => baseBmr + 5, Sex.Female => baseBmr - 161, _ => baseBmr - 78 };
        var factor = activity switch
        {
            ActivityLevel.Sedentary => 1.2,
            ActivityLevel.Light => 1.375,
            ActivityLevel.Moderate => 1.55,
            ActivityLevel.High => 1.725,
            _ => 1.9,
        };
        return bmr * factor;
    }

    /// <summary>Reparto sugerido: proteína 1,8 g/kg, grasa 25 % de kcal, el resto carbohidratos.</summary>
    public static (double Protein, double Carbs, double Fat) SuggestMacros(double kcal, double weightKg)
    {
        var protein = Math.Round(1.8 * weightKg);
        var fat = Math.Round(kcal * 0.25 / 9);
        var carbs = Math.Max(0, Math.Round((kcal - protein * 4 - fat * 9) / 4));
        return (protein, carbs, fat);
    }

    /// <summary>Validación de un alimento manual (HU-D2). Devuelve el error o null.</summary>
    public static string? Validate(Food f)
    {
        if (string.IsNullOrWhiteSpace(f.Name)) return "Escribe el nombre.";
        if (f.Kcal100 is < 0 or > 900) return "Las kcal por 100 van de 0 a 900.";
        double?[] grams = [f.Protein100, f.Carbs100, f.Fat100, f.Fiber100, f.Sugar100];
        if (grams.Any(g => g is < 0 or > 100)) return "Proteína, carbohidratos, grasa, fibra y azúcar van de 0 a 100 g.";
        if (f.Protein100 + f.Carbs100 + f.Fat100 > 100.5) return "Proteína + carbohidratos + grasa no pueden pasar de 100 g por 100.";
        if (f.SodiumMg100 is < 0 or > 40000) return "El sodio va de 0 a 40.000 mg.";
        return null;
    }

    private static string Number(double v) => Math.Round(v, 1).ToString("0.#", System.Globalization.CultureInfo.CurrentCulture);
}
