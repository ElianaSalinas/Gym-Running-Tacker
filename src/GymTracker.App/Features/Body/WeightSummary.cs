using GymTracker.App.Services;
using GymTracker.Core.Body;
using GymTracker.Core.Entities;
using GymTracker.Core.Progress;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Body;

/// <summary>Textos y serie del peso, compartidos por Inicio y Progreso.</summary>
public sealed record WeightSummary(
    bool HasData,
    string Current,
    string Change,
    string Average,
    string Bmi,
    IReadOnlyList<DailyPoint> Daily,
    IReadOnlyList<DailyPoint> Average7)
{
    /// <summary>Últimos 30 días para el gráfico de Inicio y Progreso (sección 5: tendencia de peso de 30 días).</summary>
    public DateOnly From30 { get; } = DateOnly.FromDateTime(DateTime.Today).AddDays(-29);
    public DateOnly To30 { get; } = DateOnly.FromDateTime(DateTime.Today);
    public IReadOnlyList<ChartPoint> Last30 => Chart(Daily);
    public IReadOnlyList<ChartPoint> Trend30 => Chart(Average7);

    private IReadOnlyList<ChartPoint> Chart(IReadOnlyList<DailyPoint> points) =>
        ChartMath.InRange(points, From30, To30).Select(p => new ChartPoint(p.Date, p.Date, p.Value)).ToList();

    public static WeightSummary Build(UserProfile profile, IReadOnlyList<BodyMetric> weights)
    {
        var unit = UnitConverter.Label(profile.WeightUnit);
        var daily = BodyCalculations.DailyLast(weights.Select(w =>
            (w.MeasuredAt.ToLocalTime(), UnitConverter.MassFromSi(w.ValueSi, profile.WeightUnit))));
        if (daily.Count == 0)
            return new(false, "Sin registros", "", "", "", [], []);

        var avg = BodyCalculations.MovingAverage(daily);
        var change = BodyCalculations.ChangeOver(daily, 7);
        var lastKg = weights.MaxBy(w => w.MeasuredAt)!.ValueSi;
        var bmi = BodyCalculations.Bmi(lastKg, profile.HeightCm);

        return new(
            true,
            $"{NumberText.Format(daily[^1].Value)} {unit}",
            change is { } c ? $"{NumberText.Signed(c)} {unit} vs hace 7 días" : "Aún no hay datos de hace 7 días",
            $"Media de 7 días: {NumberText.Format(avg[^1].Value)} {unit}",
            bmi is { } b
                ? $"IMC {NumberText.Format(b)} · {BodyCalculations.BmiCategory(b)} (OMS, orientativo)"
                : "Añade tu altura en Ajustes para ver el IMC",
            daily,
            avg);
    }
}
