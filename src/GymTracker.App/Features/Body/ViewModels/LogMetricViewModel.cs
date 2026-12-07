using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Body;
using GymTracker.Core.Entities;

namespace GymTracker.App.Features.Body.ViewModels;

/// <summary>Registrar un valor de una medida (peso, cintura…) en la unidad de la usuaria (HU-C1).</summary>
public partial class LogMetricViewModel(
    ProfileService profiles,
    IRepository<MeasurementType> types,
    IBodyMetricRepository metrics) : ObservableObject, IQueryAttributable
{
    private Guid _typeId;
    private MeasurementType? _type;
    private UserProfile _profile = new();

    [ObservableProperty]
    public partial string Title { get; set; } = "Registrar";

    [ObservableProperty]
    public partial string UnitLabel { get; set; } = "";

    [ObservableProperty]
    public partial string ValueText { get; set; } = "";

    [ObservableProperty]
    public partial string LastText { get; set; } = "";

    [ObservableProperty]
    public partial DateTime Date { get; set; } = DateTime.Today;

    [ObservableProperty]
    public partial TimeSpan Time { get; set; } = DateTime.Now.TimeOfDay;

    [ObservableProperty]
    public partial string Note { get; set; } = "";

    [ObservableProperty]
    public partial string Error { get; set; } = "";

    public DateTime MaxDate => DateTime.Today;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("typeId", out var id) && id is Guid g) _typeId = g;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        _profile = await profiles.GetAsync();
        var type = await types.GetAsync(_typeId);
        if (!type.IsSuccess) { Error = type.Error!; return; }
        _type = type.Value!;
        Title = _type.Name;
        UnitLabel = MetricUnits.Label(_type, _profile);

        var last = await metrics.ListForTypeAsync(_typeId);
        LastText = last.IsSuccess && last.Value!.Count > 0
            ? $"Último: {NumberText.Format(MetricUnits.FromSi(_type, last.Value![^1].ValueSi, _profile))} {UnitLabel} · {last.Value![^1].MeasuredAt.ToLocalTime():d MMM}"
            : "";
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (_type is null) return;
        if (!NumberText.TryParse(ValueText, out var value))
        {
            Error = "Escribe un número, por ejemplo 62,5.";
            return;
        }

        var si = MetricUnits.ToSi(_type, value, _profile);
        var (min, max) = MetricUnits.ValidRangeSi(_type.Kind);
        if (si < min || si > max)
        {
            Error = $"El valor parece fuera de rango ({NumberText.Format(MetricUnits.FromSi(_type, min, _profile))}–{NumberText.Format(MetricUnits.FromSi(_type, max, _profile))} {UnitLabel}).";
            return;
        }

        var when = DateTime.SpecifyKind(Date.Date + Time, DateTimeKind.Local).ToUniversalTime();
        var result = await metrics.SaveAsync(new BodyMetric
        {
            MeasurementTypeId = _type.Id,
            MeasuredAt = when,
            ValueSi = si,
            Source = MetricSource.Manual,
            Note = Note.Trim(),
        });
        if (!result.IsSuccess) { Error = $"No se pudo guardar: {result.Error}"; return; }

        await Shell.Current.GoToAsync("..");
    }
}
