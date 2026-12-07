using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Body;
using GymTracker.Core.Entities;

namespace GymTracker.App.Features.Body.ViewModels;

public sealed record MetricRow(Guid TypeId, string Name, string Value, string When);

/// <summary>Pestaña Progreso: peso con tendencia, IMC y la última medida de cada tipo.</summary>
public partial class BodyViewModel(
    ProfileService profiles,
    IRepository<MeasurementType> types,
    IBodyMetricRepository metrics) : ObservableObject
{
    public ObservableCollection<MetricRow> Measurements { get; } = [];

    [ObservableProperty]
    public partial WeightSummary? Weight { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    [ObservableProperty]
    public partial string WeightUnit { get; set; } = "";

    [RelayCommand]
    private async Task LoadAsync()
    {
        var profile = await profiles.GetAsync();
        var typeList = await types.ListAsync();
        var latest = await metrics.LatestPerTypeAsync();
        var weights = await metrics.ListForTypeAsync(MeasurementCatalog.WeightId, DateTime.UtcNow.AddDays(-90));
        if (!typeList.IsSuccess || !latest.IsSuccess || !weights.IsSuccess)
        {
            Error = typeList.Error ?? latest.Error ?? weights.Error;
            return;
        }
        Error = null;

        Weight = WeightSummary.Build(profile, weights.Value!);
        WeightUnit = GymTracker.Core.Units.UnitConverter.Label(profile.WeightUnit);

        Measurements.Clear();
        foreach (var type in typeList.Value!.Where(t => t.Id != MeasurementCatalog.WeightId).OrderBy(t => t.SortOrder).ThenBy(t => t.Name))
        {
            var unit = MetricUnits.Label(type, profile);
            var row = latest.Value!.TryGetValue(type.Id, out var m)
                ? new MetricRow(type.Id, type.Name,
                    $"{NumberText.Format(MetricUnits.FromSi(type, m.ValueSi, profile))} {unit}".Trim(),
                    m.MeasuredAt.ToLocalTime().ToString("d MMM yyyy"))
                : new MetricRow(type.Id, type.Name, "—", "");
            Measurements.Add(row);
        }
    }

    [RelayCommand]
    private Task LogWeightAsync() =>
        Shell.Current.GoToAsync("logmetric", new Dictionary<string, object> { ["typeId"] = MeasurementCatalog.WeightId });

    [RelayCommand]
    private Task OpenWeightAsync() =>
        Shell.Current.GoToAsync("metricdetail", new Dictionary<string, object> { ["typeId"] = MeasurementCatalog.WeightId });

    [RelayCommand]
    private Task OpenMetricAsync(MetricRow row) =>
        Shell.Current.GoToAsync("metricdetail", new Dictionary<string, object> { ["typeId"] = row.TypeId });

    [RelayCommand]
    private Task OpenChartsAsync() => Shell.Current.GoToAsync("charts");

    [RelayCommand]
    private Task AddCustomAsync() => Shell.Current.GoToAsync("custommeasurement");
}
