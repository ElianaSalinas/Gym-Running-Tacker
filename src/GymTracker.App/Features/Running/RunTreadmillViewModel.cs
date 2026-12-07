using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Running;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Running;

/// <summary>Un tramo en pantalla: lo que escribe la usuaria y lo que resulta (distancia, velocidad, ritmo).</summary>
public partial class TramoRow : ObservableObject
{
    [ObservableProperty] public partial string Label { get; set; } = "";
    [ObservableProperty] public partial string Duration { get; set; } = "";
    [ObservableProperty] public partial string Value { get; set; } = "";
    [ObservableProperty] public partial string Incline { get; set; } = "";
    [ObservableProperty] public partial string Result { get; set; } = "";
    [ObservableProperty] public partial bool IsValid { get; set; }

    public double Seconds { get; set; }
    public double DistanceM { get; set; }
}

/// <summary>
/// Registrar (o editar) una carrera en caminadora escribiendo los tramos: "5 min a 6 km/h, 20 min a 10 km/h…".
/// Con un solo tramo sirve para apuntar una carrera entera (tiempo y velocidad, ritmo o distancia).
/// </summary>
public partial class RunTreadmillViewModel(IRunRepository runs, ProfileService profiles) : ObservableObject, IQueryAttributable
{
    private Guid? _id;
    private RunSession? _run;
    private DistanceUnit _unit;
    private bool _loaded;

    public ObservableCollection<TramoRow> Tramos { get; } = [];

    public IList<string> InputOptions { get; } = ["Velocidad", "Ritmo", "Distancia"];

    [ObservableProperty] public partial string Name { get; set; } = "Caminadora";
    [ObservableProperty] public partial DateTime Date { get; set; } = DateTime.Today;
    [ObservableProperty] public partial TimeSpan Time { get; set; } = DateTime.Now.TimeOfDay;
    [ObservableProperty] public partial string Notes { get; set; } = "";
    [ObservableProperty] public partial int InputIndex { get; set; }
    [ObservableProperty] public partial string ValueHeader { get; set; } = "";
    [ObservableProperty] public partial string ValueHint { get; set; } = "";
    /// <summary>Teclado numérico salvo para el ritmo, que necesita los dos puntos (6:30).</summary>
    [ObservableProperty] public partial Keyboard ValueKeyboard { get; set; } = Keyboard.Numeric;
    [ObservableProperty] public partial string TotalDistance { get; set; } = "—";
    [ObservableProperty] public partial string TotalTime { get; set; } = "—";
    [ObservableProperty] public partial string TotalPace { get; set; } = "—";
    [ObservableProperty] public partial string TotalSpeed { get; set; } = "—";
    [ObservableProperty] public partial string? Error { get; set; }
    [ObservableProperty] public partial bool IsEditing { get; set; }

    public DateTime MaxDate => DateTime.Today;

    private IntervalInput Input => (IntervalInput)Math.Clamp(InputIndex, 0, 2);

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var id) && id is Guid g) _id = g;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (_loaded) return; // al volver de otra pantalla no se pierde lo escrito
        _loaded = true;
        _unit = (await profiles.GetAsync()).DistanceUnit;
        UpdateHeaders();

        if (_id is { } id)
        {
            var run = await runs.GetAsync(id);
            var intervals = await runs.GetIntervalsAsync(id);
            if (!run.IsSuccess || !intervals.IsSuccess) { Error = run.Error ?? intervals.Error; return; }
            _run = run.Value!;
            IsEditing = true;
            Name = _run.Name;
            var local = _run.StartedAt.ToLocalTime();
            Date = local.Date;
            Time = local.TimeOfDay;
            Notes = _run.Notes;
            foreach (var i in intervals.Value!)
                AddRow(TreadmillMath.DurationText(i.Seconds), TreadmillMath.ValueText(Input, i.Seconds, i.DistanceM, _unit),
                    i.InclinePercent is { } inc ? NumberText.Format(inc, 1) : "");
        }
        if (Tramos.Count == 0) AddRow("", "", "");
        Recalculate();
    }

    partial void OnInputIndexChanged(int oldValue, int newValue)
    {
        if (!_loaded) return;
        // Convierte lo ya escrito a la nueva forma (p. ej. de km/h a ritmo) para no perderlo.
        foreach (var row in Tramos)
            if (row.IsValid) row.Value = TreadmillMath.ValueText((IntervalInput)Math.Clamp(newValue, 0, 2), row.Seconds, row.DistanceM, _unit);
        UpdateHeaders();
        Recalculate();
    }

    private void UpdateHeaders()
    {
        var u = UnitConverter.Label(_unit);
        (ValueHeader, ValueHint) = Input switch
        {
            IntervalInput.Speed => (_unit == DistanceUnit.Mi ? "mph" : "km/h", "Ej.: 8,5"),
            IntervalInput.Pace => ($"min/{u}", "Ej.: 6:30"),
            _ => (u, "Ej.: 1,2"),
        };
        ValueKeyboard = Input == IntervalInput.Pace ? Keyboard.Default : Keyboard.Numeric;
    }

    /// <summary>Añade un tramo copiando la velocidad e inclinación del anterior (lo normal en intervalos).</summary>
    [RelayCommand]
    private void AddTramo()
    {
        var last = Tramos.LastOrDefault();
        AddRow("", last?.Value ?? "", last?.Incline ?? "");
        Recalculate();
    }

    [RelayCommand]
    private void RemoveTramo(TramoRow row)
    {
        row.PropertyChanged -= OnRowChanged;
        Tramos.Remove(row);
        if (Tramos.Count == 0) AddRow("", "", "");
        Recalculate();
    }

    private void AddRow(string duration, string value, string incline)
    {
        var row = new TramoRow { Duration = duration, Value = value, Incline = incline };
        row.PropertyChanged += OnRowChanged;
        Tramos.Add(row);
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TramoRow.Duration) or nameof(TramoRow.Value)) Recalculate();
    }

    private void Recalculate()
    {
        var label = UnitConverter.Label(_unit);
        var start = 0.0;
        for (var i = 0; i < Tramos.Count; i++)
        {
            var row = Tramos[i];
            var seconds = TreadmillMath.ParseDuration(row.Duration);
            var meters = seconds is { } s ? TreadmillMath.DistanceM(Input, s, row.Value, _unit) : null;
            row.IsValid = seconds is not null && meters is not null;
            row.Seconds = seconds ?? 0;
            row.DistanceM = meters ?? 0;
            var range = seconds is { } sec ? $" · min {Minute(start)}–{Minute(start + sec)}" : "";
            row.Label = $"Tramo {i + 1}{range}";
            row.Result = row.IsValid
                ? $"{RunText.Distance(row.DistanceM, _unit)} · {TreadmillMath.FormatSpeed(TreadmillMath.Speed(row.Seconds, row.DistanceM, _unit), _unit)} · {RunMath.FormatPace(RunMath.Pace(row.Seconds, row.DistanceM, _unit))} /{label}"
                : seconds is null ? "Escribe la duración (25 o 5:30)" : $"Escribe {Missing()}";
            start += seconds ?? 0;
        }

        var valid = Tramos.Where(r => r.IsValid).Select(r => new TreadmillTramo(r.Seconds, r.DistanceM)).ToList();
        var total = TreadmillMath.TotalSeconds(valid);
        var meters2 = TreadmillMath.TotalMeters(valid);
        TotalTime = valid.Count == 0 ? "—" : RunMath.FormatDuration(total);
        TotalDistance = valid.Count == 0 ? "—" : RunText.Distance(meters2, _unit);
        TotalPace = RunText.AveragePace(total, meters2, _unit);
        TotalSpeed = TreadmillMath.FormatSpeed(TreadmillMath.Speed(total, meters2, _unit), _unit);
    }

    private static string Minute(double seconds) => RunMath.FormatDuration(seconds);

    private string Missing() => Input switch
    {
        IntervalInput.Speed => "la velocidad",
        IntervalInput.Pace => "el ritmo (6:30)",
        _ => "la distancia",
    };

    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task SaveAsync() => UiGuard.RunAsync("Guardar caminadora", async () =>
    {
        Recalculate();
        var invalid = Tramos.Where(r => !r.IsValid && (r.Duration.Trim().Length > 0 || r.Value.Trim().Length > 0)).ToList();
        if (invalid.Count > 0) { Error = $"Revisa {invalid[0].Label.Split(" · ")[0].ToLowerInvariant()}: {invalid[0].Result.ToLowerInvariant()}."; return; }
        var intervals = Tramos.Where(r => r.IsValid).Select(r => new RunInterval
        {
            Seconds = r.Seconds,
            DistanceM = r.DistanceM,
            InclinePercent = TreadmillMath.ParseNumber(r.Incline) is { } inc && inc <= 40 ? inc : null,
        }).ToList();
        if (intervals.Count == 0) { Error = "Añade al menos un tramo con duración y velocidad."; return; }

        var run = _run ?? new RunSession();
        run.Name = string.IsNullOrWhiteSpace(Name) ? "Caminadora" : Name.Trim();
        run.StartedAt = DateTime.SpecifyKind(Date.Date + Time, DateTimeKind.Local).ToUniversalTime();
        run.Notes = Notes.Trim();
        var saved = await runs.SaveTreadmillAsync(run, intervals);
        if (!saved.IsSuccess) { Error = saved.Error; return; }
        Error = null;

        // Al crear, se pasa al resumen; al editar, se vuelve a él.
        if (IsEditing) await Shell.Current.GoToAsync("..");
        else await Shell.Current.GoToAsync("../runsummary", new Dictionary<string, object> { ["id"] = saved.Value!.Id });
    });
}
