using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Body;
using GymTracker.Core.Entities;
using GymTracker.Core.Progress;

namespace GymTracker.App.Features.Body.ViewModels;

public sealed record MetricEntry(Guid Id, string Value, string When, string Note);

/// <summary>Historial de una medida: gráfico, lista y borrado (va a la papelera).</summary>
public partial class MetricDetailViewModel(
    ProfileService profiles,
    IRepository<MeasurementType> types,
    IBodyMetricRepository metrics) : ObservableObject, IQueryAttributable
{
    private Guid _typeId;
    private bool _ready;

    public IList<string> PeriodOptions { get; } = ["Semana", "Mes", "Año"];

    [ObservableProperty]
    public partial int PeriodIndex { get; set; } = 1;

    [ObservableProperty]
    public partial IReadOnlyList<ChartPoint> Points { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ChartPoint> Trend { get; set; } = [];

    [ObservableProperty]
    public partial DateOnly? From { get; set; }

    [ObservableProperty]
    public partial DateOnly? To { get; set; }

    [ObservableProperty]
    public partial string Unit { get; set; } = "";

    [ObservableProperty]
    public partial string Legend { get; set; } = "";

    partial void OnPeriodIndexChanged(int value)
    {
        if (_ready) LoadCommand.Execute(null);
    }

    public ObservableCollection<MetricEntry> Entries { get; } = [];

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    [ObservableProperty]
    public partial string Summary { get; set; } = "";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("typeId", out var id) && id is Guid g) _typeId = g;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        _ready = true;
        var profile = await profiles.GetAsync();
        var type = await types.GetAsync(_typeId);
        var list = await metrics.ListForTypeAsync(_typeId);
        if (!type.IsSuccess || !list.IsSuccess) { Summary = type.Error ?? list.Error ?? ""; return; }

        var t = type.Value!;
        var unit = MetricUnits.Label(t, profile);
        Title = t.Name;
        Unit = unit;

        var daily = BodyCalculations.DailyLast(list.Value!.Select(m =>
            (m.MeasuredAt.ToLocalTime(), MetricUnits.FromSi(t, m.ValueSi, profile))));
        var period = (ChartPeriod)Math.Clamp(PeriodIndex, 0, 2);
        var today = DateOnly.FromDateTime(DateTime.Today);
        (From, To) = ChartMath.Range(period, today);
        Points = ChartMath.Points(daily, period, today, ChartAggregate.Average);
        Trend = ChartMath.Weekly(period)
            ? []
            : ChartMath.InRange(BodyCalculations.MovingAverage(daily), From.Value, To.Value)
                .Select(p => new ChartPoint(p.Date, p.Date, p.Value)).ToList();
        Legend = ChartMath.Weekly(period)
            ? "Cada punto: media de la semana"
            : "Puntos: valor de cada día · línea rosa: media de 7 días";
        Summary = daily.Count == 0
            ? "Aún no hay registros."
            : $"{list.Value!.Count} registros · media de 7 días: {NumberText.Format(BodyCalculations.MovingAverage(daily)[^1].Value)} {unit}".Trim();

        Entries.Clear();
        foreach (var m in list.Value!.OrderByDescending(m => m.MeasuredAt))
            Entries.Add(new MetricEntry(
                m.Id,
                $"{NumberText.Format(MetricUnits.FromSi(t, m.ValueSi, profile))} {unit}".Trim(),
                m.MeasuredAt.ToLocalTime().ToString("ddd d MMM yyyy, HH:mm"),
                m.Note));
    }

    [RelayCommand]
    private Task AddAsync() =>
        Shell.Current.GoToAsync("logmetric", new Dictionary<string, object> { ["typeId"] = _typeId });

    [RelayCommand]
    private async Task DeleteAsync(MetricEntry entry)
    {
        var ok = await Shell.Current.DisplayAlertAsync("Borrar registro",
            $"¿Borrar {entry.Value} del {entry.When}? Se guarda 30 días en la papelera.", "Borrar", "Cancelar");
        if (!ok) return;
        await metrics.DeleteAsync(entry.Id);
        await LoadAsync();
    }
}
