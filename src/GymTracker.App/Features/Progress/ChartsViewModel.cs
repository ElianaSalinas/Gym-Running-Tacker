using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Body;
using GymTracker.Core.Progress;

namespace GymTracker.App.Features.Progress;

/// <summary>Gráficos de peso, calorías, pasos y volumen por semana, mes o año (RF-10).</summary>
public partial class ChartsViewModel(ProfileService profiles, ProgressData data) : ObservableObject, IQueryAttributable
{
    private bool _ready;

    public IList<string> MetricOptions { get; } = ["Peso", "Calorías", "Pasos", "Volumen", "Correr"];
    public IList<string> PeriodOptions { get; } = ["Semana", "Mes", "Año"];

    [ObservableProperty]
    public partial int MetricIndex { get; set; }

    [ObservableProperty]
    public partial int PeriodIndex { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<ChartPoint> Points { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ChartPoint> Trend { get; set; } = [];

    [ObservableProperty]
    public partial bool Bars { get; set; }

    [ObservableProperty]
    public partial double? Goal { get; set; }

    [ObservableProperty]
    public partial string Unit { get; set; } = "";

    [ObservableProperty]
    public partial int Decimals { get; set; }

    [ObservableProperty]
    public partial DateOnly? From { get; set; }

    [ObservableProperty]
    public partial DateOnly? To { get; set; }

    [ObservableProperty]
    public partial string Headline { get; set; } = "";

    [ObservableProperty]
    public partial string Detail { get; set; } = "";

    [ObservableProperty]
    public partial string Comparison { get; set; } = "";

    [ObservableProperty]
    public partial string Legend { get; set; } = "";

    [ObservableProperty]
    public partial string EmptyText { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("metric", out var m) && m is ChartMetric metric) MetricIndex = (int)metric;
    }

    partial void OnMetricIndexChanged(int value) => Reload();

    partial void OnPeriodIndexChanged(int value) => Reload();

    private void Reload()
    {
        if (_ready) LoadCommand.Execute(null);
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        _ready = true;
        var profile = await profiles.GetAsync();
        var metric = (ChartMetric)Math.Clamp(MetricIndex, 0, 4);
        var period = (ChartPeriod)Math.Clamp(PeriodIndex, 0, 2);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var (from, to) = ChartMath.Range(period, today);
        var (prevFrom, prevTo) = ChartMath.PreviousRange(period, today);

        var spec = await data.SpecAsync(metric, profile);
        var loaded = await data.DailyAsync(metric, prevFrom, to, profile);
        if (!loaded.IsSuccess) { Error = loaded.Error; return; }
        Error = null;
        var daily = loaded.Value!;

        var weekly = ChartMath.Weekly(period);
        Bars = spec.Bars;
        Goal = spec.Goal;
        Unit = spec.Unit;
        Decimals = spec.Decimals;
        From = from;
        To = to;
        Points = ChartMath.Points(daily, period, today, spec.YearAggregate);
        Trend = metric == ChartMetric.Weight && !weekly
            ? ChartMath.InRange(BodyCalculations.MovingAverage(daily), from, to).Select(p => new ChartPoint(p.Date, p.Date, p.Value)).ToList()
            : [];
        EmptyText = EmptyFor(metric);

        var days = ChartMath.Days(period);
        var previousName = period switch
        {
            ChartPeriod.Week => "la semana anterior",
            ChartPeriod.Month => "los 30 días anteriores",
            _ => "el año anterior",
        };
        var current = ChartMath.Average(daily, from, to);
        var previous = ChartMath.Average(daily, prevFrom, prevTo);
        var withData = ChartMath.DaysWithData(daily, from, to);
        Comparison = "";

        switch (metric)
        {
            case ChartMetric.Weight:
                var inRange = ChartMath.InRange(daily, from, to);
                Headline = current is { } w ? $"Media: {ProgressData.Format(spec, w)}" : "Sin pesajes en este periodo";
                Detail = inRange.Count >= 2
                    ? $"Cambio en el periodo: {NumberText.Signed(inRange[^1].Value - inRange[0].Value)} {spec.Unit} ({inRange.Count} pesajes)"
                    : inRange.Count == 1 ? "Un pesaje en este periodo" : "";
                if (current is { } c && previous is { } p)
                    Comparison = $"{NumberText.Signed(c - p)} {spec.Unit} de media vs {previousName}";
                Legend = weekly ? "Cada punto: media de la semana" : "Puntos: peso de cada día · línea rosa: media de 7 días";
                break;

            case ChartMetric.Calories:
                Headline = current is { } k ? $"Media: {ProgressData.Format(spec, k)}/día" : "Sin comidas registradas en este periodo";
                Detail = $"Días registrados: {withData} de {days}" +
                         (spec.Goal is { } kg ? $" · objetivo {ProgressData.Format(spec, kg)}" : "");
                Comparison = Percent(current, previous, previousName);
                Legend = (weekly ? "Cada barra: media diaria de la semana" : "Cada barra: un día") + " · punteada: objetivo";
                break;

            case ChartMetric.Steps:
                Headline = current is { } s ? $"Media: {ProgressData.Format(spec, s)}/día" : "Sin pasos en este periodo";
                Detail = spec.Goal is { } sg
                    ? $"Objetivo de {ProgressData.Format(spec, sg)} cumplido {ChartMath.DaysAtOrAbove(daily, from, to, sg)} de {days} días"
                    : "";
                Comparison = Percent(current, previous, previousName);
                Legend = (weekly ? "Cada barra: media diaria de la semana" : "Cada barra: un día") + " · punteada: objetivo";
                break;

            case ChartMetric.Running:
                var km = ChartMath.Total(daily, from, to);
                Headline = withData > 0 ? $"Total: {ProgressData.Format(spec, km)}" : "Sin carreras en este periodo";
                Detail = withData > 0 ? $"{withData} {(withData == 1 ? "día" : "días")} de carrera" : "";
                var prevKm = ChartMath.Total(daily, prevFrom, prevTo);
                Comparison = Percent(withData > 0 ? km : null, prevKm > 0 ? prevKm : null, previousName);
                Legend = weekly ? "Cada barra: distancia de la semana" : "Cada barra: distancia del día";
                break;

            default:
                var total = ChartMath.Total(daily, from, to);
                Headline = withData > 0 ? $"Total: {ProgressData.Format(spec, total)}" : "Sin entrenos en este periodo";
                Detail = withData > 0 ? $"{withData} {(withData == 1 ? "día" : "días")} de entreno · peso × repeticiones, sin calentamiento" : "";
                var prevTotal = ChartMath.Total(daily, prevFrom, prevTo);
                Comparison = Percent(withData > 0 ? total : null, prevTotal > 0 ? prevTotal : null, previousName);
                Legend = weekly ? "Cada barra: total de la semana" : "Cada barra: un día";
                break;
        }
    }

    private static string Percent(double? current, double? previous, string previousName) =>
        ChartMath.PercentChange(current, previous) is { } pct
            ? $"{NumberText.Signed(pct, 0)} % vs {previousName}"
            : "";

    private static string EmptyFor(ChartMetric metric) => metric switch
    {
        ChartMetric.Weight => "Sin pesajes en este periodo. Registra tu peso en Progreso.",
        ChartMetric.Calories => "Sin comidas en este periodo. Regístralas en Nutrición.",
        ChartMetric.Steps => "Sin pasos en este periodo. Conecta Health Connect o regístralos a mano.",
        ChartMetric.Running => "Sin carreras en este periodo. Empieza una en Entrenar > Correr.",
        _ => "Sin entrenos terminados en este periodo.",
    };
}
