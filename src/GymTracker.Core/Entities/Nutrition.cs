namespace GymTracker.Core.Entities;

public enum FoodSource { Manual = 0, Usda = 1, OpenFoodFacts = 2 }

public enum Meal { Breakfast = 0, Lunch = 1, Dinner = 2, Snack = 3 }

/// <summary>
/// Alimento con valores por 100 g (o 100 ml si es líquido). Los de USDA y Open Food Facts
/// se guardan como copia local al elegirlos, y se pueden corregir.
/// </summary>
public class Food : EntityBase
{
    public string Name { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Barcode { get; set; } = "";
    public FoodSource Source { get; set; }
    public string SourceId { get; set; } = "";
    /// <summary>true: los valores son por 100 ml.</summary>
    public bool IsLiquid { get; set; }
    public double Kcal100 { get; set; }
    public double Protein100 { get; set; }
    public double Carbs100 { get; set; }
    public double Fat100 { get; set; }
    public double? Fiber100 { get; set; }
    public double? Sugar100 { get; set; }
    public double? SodiumMg100 { get; set; }
}

/// <summary>Medida casera de un alimento: "1 unidad = 50 g", "1 taza = 240 g".</summary>
public class FoodServing : EntityBase
{
    public Guid FoodId { get; set; }
    public string Label { get; set; } = "";
    public double Grams { get; set; }
}

/// <summary>
/// Una línea del diario. Guarda una copia de los valores calculados: si luego se corrige
/// el alimento, el histórico no cambia.
/// </summary>
public class FoodLog : EntityBase
{
    /// <summary>Día del calendario local (hora 00:00).</summary>
    public DateTime Day { get; set; }
    public Meal Meal { get; set; }
    public Guid FoodId { get; set; }
    public string FoodName { get; set; } = "";
    public double Quantity { get; set; }
    public string Unit { get; set; } = "g";
    /// <summary>Gramos (o ml) equivalentes a Quantity × Unit.</summary>
    public double Grams { get; set; }
    public double Kcal { get; set; }
    public double Protein { get; set; }
    public double Carbs { get; set; }
    public double Fat { get; set; }
    public double? Fiber { get; set; }
    public double? Sugar { get; set; }
    public double? SodiumMg { get; set; }
    public DateTime LoggedAt { get; set; }
}

public class WaterLog : EntityBase
{
    /// <summary>Día del calendario local (hora 00:00).</summary>
    public DateTime Day { get; set; }
    public DateTime LoggedAt { get; set; }
    public double Ml { get; set; }
}

/// <summary>
/// Objetivos diarios. Cada cambio crea una fila nueva con la fecha desde la que rige,
/// así los días pasados se comparan con el objetivo que tenían (RF-07).
/// </summary>
public class NutritionGoal : EntityBase
{
    public DateTime EffectiveFrom { get; set; }
    public double Kcal { get; set; } = 2000;
    public double ProteinG { get; set; } = 120;
    public double CarbsG { get; set; } = 220;
    public double FatG { get; set; } = 65;
    public double WaterMl { get; set; } = 2000;
}
