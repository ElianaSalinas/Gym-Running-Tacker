using GymTracker.Core.Body;

namespace GymTracker.Core.Progress;

public enum ChartMetric { Weight, Calories, Steps, Volume, Running }

public enum ChartPeriod { Week, Month, Year }

public enum ChartAggregate { Average, Sum }

/// <summary>Un punto o barra del gráfico: cubre de Start a End (un día, o una semana en la vista anual).</summary>
public readonly record struct ChartPoint(DateOnly Start, DateOnly End, double Value);

/// <summary>Periodos, agrupación y comparaciones de los gráficos (RF-10). C# puro, sin MAUI.</summary>
public static class ChartMath
{
    public static int Days(ChartPeriod period) => period switch
    {
        ChartPeriod.Week => 7,
        ChartPeriod.Month => 30,
        _ => 365,
    };

    /// <summary>Los últimos N días terminando hoy (incluido).</summary>
    public static (DateOnly From, DateOnly To) Range(ChartPeriod period, DateOnly today) =>
        (today.AddDays(-(Days(period) - 1)), today);

    /// <summary>El periodo de la misma duración justo antes de <see cref="Range"/>.</summary>
    public static (DateOnly From, DateOnly To) PreviousRange(ChartPeriod period, DateOnly today)
    {
        var (from, _) = Range(period, today);
        return (from.AddDays(-Days(period)), from.AddDays(-1));
    }

    /// <summary>En la vista anual cada punto es una semana; en las demás, un día.</summary>
    public static bool Weekly(ChartPeriod period) => period == ChartPeriod.Year;

    public static IReadOnlyList<DailyPoint> InRange(IEnumerable<DailyPoint> daily, DateOnly from, DateOnly to) =>
        daily.Where(d => d.Date >= from && d.Date <= to).OrderBy(d => d.Date).ToList();

    /// <summary>
    /// Puntos del periodo. Los días sin dato no se dibujan (no cuentan como cero).
    /// En la vista anual se agrupan en semanas que terminan hoy, hace 7 días, etc.
    /// </summary>
    public static IReadOnlyList<ChartPoint> Points(IEnumerable<DailyPoint> daily, ChartPeriod period, DateOnly today, ChartAggregate aggregate)
    {
        var (from, to) = Range(period, today);
        var days = InRange(daily, from, to);
        if (!Weekly(period))
            return days.Select(d => new ChartPoint(d.Date, d.Date, d.Value)).ToList();

        return days
            .GroupBy(d => (today.DayNumber - d.Date.DayNumber) / 7)
            .OrderByDescending(g => g.Key)
            .Select(g =>
            {
                var end = today.AddDays(-7 * g.Key);
                var start = end.AddDays(-6);
                if (start < from) start = from;
                var value = aggregate == ChartAggregate.Sum ? g.Sum(d => d.Value) : g.Average(d => d.Value);
                return new ChartPoint(start, end, value);
            })
            .ToList();
    }

    /// <summary>Media de los días con dato. Null si no hay ninguno.</summary>
    public static double? Average(IEnumerable<DailyPoint> daily, DateOnly from, DateOnly to)
    {
        var days = InRange(daily, from, to);
        return days.Count == 0 ? null : days.Average(d => d.Value);
    }

    public static double Total(IEnumerable<DailyPoint> daily, DateOnly from, DateOnly to) =>
        InRange(daily, from, to).Sum(d => d.Value);

    public static int DaysWithData(IEnumerable<DailyPoint> daily, DateOnly from, DateOnly to) =>
        InRange(daily, from, to).Count;

    public static int DaysAtOrAbove(IEnumerable<DailyPoint> daily, DateOnly from, DateOnly to, double goal) =>
        InRange(daily, from, to).Count(d => d.Value >= goal);

    /// <summary>Cambio en % de <paramref name="previous"/> a <paramref name="current"/>. Null si falta alguno o el anterior es 0.</summary>
    public static double? PercentChange(double? current, double? previous) =>
        current is { } c && previous is { } p && p != 0 ? (c - p) / p * 100 : null;
}
