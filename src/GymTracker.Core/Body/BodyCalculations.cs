namespace GymTracker.Core.Body;

public readonly record struct DailyPoint(DateOnly Date, double Value);

/// <summary>Cálculos corporales en C# puro (sección 10: IMC, media móvil del peso).</summary>
public static class BodyCalculations
{
    /// <summary>IMC = kg / m². Null si falta un dato o no es válido.</summary>
    public static double? Bmi(double? weightKg, double? heightCm)
    {
        if (weightKg is not > 0 || heightCm is not > 0) return null;
        var m = heightCm.Value / 100;
        return weightKg.Value / (m * m);
    }

    /// <summary>Categoría del IMC según la OMS (adultos). Es orientativa, no un diagnóstico.</summary>
    public static string BmiCategory(double bmi) => bmi switch
    {
        < 18.5 => "bajo peso",
        < 25 => "rango normal",
        < 30 => "sobrepeso",
        _ => "obesidad",
    };

    /// <summary>
    /// Un valor por día: la última medida de ese día (hora local).
    /// Si la usuaria se pesa dos veces, cuenta la última.
    /// </summary>
    public static IReadOnlyList<DailyPoint> DailyLast(IEnumerable<(DateTime LocalTime, double Value)> samples) =>
        samples
            .GroupBy(s => DateOnly.FromDateTime(s.LocalTime))
            .Select(g => new DailyPoint(g.Key, g.MaxBy(s => s.LocalTime).Value))
            .OrderBy(p => p.Date)
            .ToList();

    /// <summary>
    /// Media móvil de los días con dato dentro de la ventana [día − (windowDays − 1), día] (HU-C2).
    /// Los días sin medida no cuentan como cero: simplemente no entran en la media.
    /// </summary>
    public static IReadOnlyList<DailyPoint> MovingAverage(IReadOnlyList<DailyPoint> daily, int windowDays = 7)
    {
        var result = new List<DailyPoint>(daily.Count);
        var start = 0;
        double sum = 0;
        for (var i = 0; i < daily.Count; i++)
        {
            sum += daily[i].Value;
            var from = daily[i].Date.AddDays(-(windowDays - 1));
            while (daily[start].Date < from) sum -= daily[start++].Value;
            result.Add(new DailyPoint(daily[i].Date, sum / (i - start + 1)));
        }
        return result;
    }

    /// <summary>
    /// Cambio entre el último valor y el valor del día más cercano a hace <paramref name="days"/> días
    /// (sin pasar de esa fecha). Null si no hay dato tan antiguo.
    /// </summary>
    public static double? ChangeOver(IReadOnlyList<DailyPoint> daily, int days)
    {
        if (daily.Count < 2) return null;
        var last = daily[^1];
        var target = last.Date.AddDays(-days);
        var before = daily.LastOrDefault(p => p.Date <= target);
        return before == default ? null : last.Value - before.Value;
    }
}
