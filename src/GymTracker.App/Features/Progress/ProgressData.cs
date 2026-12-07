using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Body;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;
using GymTracker.Core.Progress;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Progress;

/// <summary>Cómo se dibuja y resume una métrica (RF-10, sección 9: barras para totales, línea para evolución).</summary>
public sealed record MetricSpec(ChartMetric Metric, string Name, string Unit, bool Bars, int Decimals, ChartAggregate YearAggregate, double? Goal);

/// <summary>Series diarias de cada métrica en las unidades de la usuaria. Las usan Inicio y Gráficos.</summary>
public sealed class ProgressData(
    IBodyMetricRepository metrics,
    INutritionRepository nutrition,
    IActivityRepository activity,
    ISessionRepository sessions,
    IRunRepository runs)
{
    public async Task<MetricSpec> SpecAsync(ChartMetric metric, UserProfile profile) => metric switch
    {
        ChartMetric.Weight => new(metric, "Peso", UnitConverter.Label(profile.WeightUnit), false, 1, ChartAggregate.Average, null),
        ChartMetric.Calories => new(metric, "Calorías", "kcal", true, 0, ChartAggregate.Average,
            (await nutrition.CurrentGoalAsync(DateTime.Today)).Value?.Kcal),
        ChartMetric.Steps => new(metric, "Pasos", "pasos", true, 0, ChartAggregate.Average, profile.StepGoal),
        ChartMetric.Running => new(metric, "Correr", UnitConverter.Label(profile.DistanceUnit), true, 1, ChartAggregate.Sum, null),
        _ => new(metric, "Volumen", UnitConverter.Label(profile.WeightUnit), true, 0, ChartAggregate.Sum, null),
    };

    /// <summary>Un valor por día con dato entre <paramref name="from"/> y <paramref name="to"/> (incluidos).</summary>
    public async Task<Result<IReadOnlyList<DailyPoint>>> DailyAsync(ChartMetric metric, DateOnly from, DateOnly to, UserProfile profile)
    {
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.ToDateTime(TimeOnly.MinValue);
        switch (metric)
        {
            case ChartMetric.Weight:
                var weights = await metrics.ListForTypeAsync(MeasurementCatalog.WeightId, start.AddDays(-1).ToUniversalTime());
                if (!weights.IsSuccess) return Fail(weights.Error);
                return Ok(BodyCalculations.DailyLast(weights.Value!.Select(w =>
                        (w.MeasuredAt.ToLocalTime(), UnitConverter.MassFromSi(w.ValueSi, profile.WeightUnit))))
                    .Where(p => p.Date >= from && p.Date <= to).ToList());

            case ChartMetric.Calories:
                var kcal = await nutrition.DailyKcalAsync(start, end);
                return kcal.IsSuccess ? Ok(kcal.Value!) : Fail(kcal.Error);

            case ChartMetric.Steps:
                var days = await activity.ListAsync(start, end);
                if (!days.IsSuccess) return Fail(days.Error);
                return Ok(days.Value!.Where(d => d.Steps > 0)
                    .Select(d => new DailyPoint(DateOnly.FromDateTime(d.Day), d.Steps)).ToList());

            case ChartMetric.Running:
                var runList = await runs.ListFinishedSinceAsync(start.AddDays(-1).ToUniversalTime());
                if (!runList.IsSuccess) return Fail(runList.Error);
                return Ok(runList.Value!
                    .GroupBy(r => DateOnly.FromDateTime(r.StartedAt.ToLocalTime()))
                    .Where(g => g.Key >= from && g.Key <= to)
                    .Select(g => new DailyPoint(g.Key, UnitConverter.DistanceFromMeters(g.Sum(r => r.DistanceM), profile.DistanceUnit)))
                    .OrderBy(p => p.Date)
                    .ToList());

            default:
                var list = await sessions.ListFinishedSinceAsync(start.AddDays(-1).ToUniversalTime());
                if (!list.IsSuccess) return Fail(list.Error);
                return Ok(list.Value!
                    .GroupBy(s => DateOnly.FromDateTime(s.StartedAt.ToLocalTime()))
                    .Where(g => g.Key >= from && g.Key <= to)
                    .Select(g => new DailyPoint(g.Key, UnitConverter.MassFromSi(g.Sum(s => s.VolumeKg), profile.WeightUnit)))
                    .OrderBy(p => p.Date)
                    .ToList());
        }
    }

    /// <summary>Cifra con su unidad, con las mismas reglas que el gráfico.</summary>
    public static string Format(MetricSpec spec, double value) => $"{NumberText.Format(value, spec.Decimals)} {spec.Unit}";

    private static Result<IReadOnlyList<DailyPoint>> Ok(IReadOnlyList<DailyPoint> points) => Result<IReadOnlyList<DailyPoint>>.Ok(points);

    private static Result<IReadOnlyList<DailyPoint>> Fail(string? error) =>
        Result<IReadOnlyList<DailyPoint>>.Fail(error ?? "No se pudieron leer los datos.");
}
