using System.Collections.ObjectModel;
using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Running;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Running;

public sealed record SplitRow(string Label, string Pace, double Bar);

public sealed record TramoSummaryRow(string Label, string Detail);

/// <summary>Resumen de una carrera: ruta (o tramos en caminadora), cifras, parciales e imagen para compartir.</summary>
public partial class RunSummaryViewModel(IRunRepository runs, ProfileService profiles, IFileSaver fileSaver) : ObservableObject, IQueryAttributable
{
    private Guid _id;
    private RunSession? _run;
    private IReadOnlyList<GeoSample> _samples = [];
    private DistanceUnit _unit;
    private IReadOnlyList<TreadmillTramo> _tramos = [];

    public ObservableCollection<SplitRow> Splits { get; } = [];
    public ObservableCollection<TramoSummaryRow> TramoRows { get; } = [];

    [ObservableProperty] public partial string Title { get; set; } = "Carrera";
    [ObservableProperty] public partial string When { get; set; } = "";
    [ObservableProperty] public partial string Distance { get; set; } = "";
    [ObservableProperty] public partial string Time { get; set; } = "";
    [ObservableProperty] public partial string Pace { get; set; } = "";
    [ObservableProperty] public partial string TotalTime { get; set; } = "";
    [ObservableProperty] public partial string Elevation { get; set; } = "";
    [ObservableProperty] public partial string Steps { get; set; } = "";
    [ObservableProperty] public partial string Cadence { get; set; } = "";
    [ObservableProperty] public partial bool HasSplits { get; set; }
    [ObservableProperty] public partial IReadOnlyList<GeoSample> Points { get; set; } = [];
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial bool IsTreadmill { get; set; }
    [ObservableProperty] public partial bool IsGps { get; set; } = true;
    [ObservableProperty] public partial IReadOnlyList<TreadmillTramo> Tramos { get; set; } = [];
    [ObservableProperty] public partial DistanceUnit Unit { get; set; }
    [ObservableProperty] public partial string AverageSpeed { get; set; } = "";
    [ObservableProperty] public partial string Notes { get; set; } = "";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var id) && id is Guid g) _id = g;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        _unit = (await profiles.GetAsync()).DistanceUnit;
        var run = await runs.GetAsync(_id);
        var points = await runs.GetPointsAsync(_id);
        if (!run.IsSuccess || !points.IsSuccess) { Message = run.Error ?? points.Error; return; }
        _run = run.Value!;
        _samples = points.Value!;

        Title = _run.Name;
        When = RunText.When(_run.StartedAt);
        Distance = RunText.Distance(_run.DistanceM, _unit);
        Time = RunMath.FormatDuration(_run.MovingSeconds);
        Pace = RunText.AveragePace(_run.MovingSeconds, _run.DistanceM, _unit);
        TotalTime = RunMath.FormatDuration(_run.ElapsedSeconds);
        Elevation = $"+{_run.ElevationGainM:0} m";
        Steps = _run.Steps > 0 ? RunText.Steps(_run.Steps) : "—";
        Cadence = RunText.Cadence(_run.Steps, _run.MovingSeconds);
        Points = _samples;
        Unit = _unit;
        IsTreadmill = _run.Kind == RunKind.Treadmill;
        IsGps = !IsTreadmill;
        Notes = _run.Notes;
        AverageSpeed = TreadmillMath.FormatSpeed(TreadmillMath.Speed(_run.MovingSeconds, _run.DistanceM, _unit), _unit);

        TramoRows.Clear();
        _tramos = [];
        if (IsTreadmill)
        {
            var intervals = await runs.GetIntervalsAsync(_id);
            if (!intervals.IsSuccess) { Message = intervals.Error; return; }
            _tramos = intervals.Value!.Select(i => new TreadmillTramo(i.Seconds, i.DistanceM)).ToList();
            var start = 0.0;
            foreach (var i in intervals.Value!)
            {
                var speed = TreadmillMath.FormatSpeed(TreadmillMath.Speed(i.Seconds, i.DistanceM, _unit), _unit);
                var incline = i.InclinePercent is { } inc && inc > 0 ? $" · {inc:0.#} % incl." : "";
                TramoRows.Add(new TramoSummaryRow(
                    $"{RunMath.FormatDuration(start)}–{RunMath.FormatDuration(start + i.Seconds)}",
                    $"{speed} · {RunText.AveragePace(i.Seconds, i.DistanceM, _unit)} · {RunText.Distance(i.DistanceM, _unit)}{incline}"));
                start += i.Seconds;
            }
        }
        Tramos = _tramos;

        // Parciales por km (o milla); la barra compara cada uno con el más lento.
        var stats = RunMath.Compute(_samples, _unit);
        var label = UnitConverter.Label(_unit);
        var slowest = stats.Splits.Count == 0 ? 1 : stats.Splits.Max(s => s.Seconds);
        Splits.Clear();
        foreach (var s in stats.Splits)
            Splits.Add(new SplitRow($"{label} {s.Number}", $"{RunMath.FormatPace(s.Seconds)} /{label}", s.Seconds / slowest));
        HasSplits = Splits.Count > 0;
    }

    private (string Name, byte[] Png)? Image()
    {
        if (_run is null) return null;
        var name = $"carrera-{_run.StartedAt.ToLocalTime():yyyyMMdd-HHmm}.png";
        return (name, RunImage.Render(_run, _samples, _unit, _tramos));
    }

    [RelayCommand]
    private async Task ShareAsync()
    {
        if (Image() is not { } image) return;
        var path = Path.Combine(FileSystem.CacheDirectory, image.Name);
        await File.WriteAllBytesAsync(path, image.Png);
        await Share.Default.RequestAsync(new ShareFileRequest { Title = Title, File = new ShareFile(path, "image/png") });
    }

    [RelayCommand]
    private async Task SaveImageAsync()
    {
        if (Image() is not { } image) return;
        using var stream = new MemoryStream(image.Png);
        var saved = await fileSaver.SaveAsync(image.Name, stream);
        Message = saved.IsSuccessful ? $"Imagen guardada: {saved.FilePath}" : "No se guardó la imagen.";
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task DeleteAsync() => UiGuard.RunAsync("Borrar carrera", async () =>
    {
        if (_run is null) return;
        if (!await UiGuard.ConfirmAsync("Borrar carrera", "Se guarda 30 días en la papelera.", "Borrar")) return;
        var deleted = await runs.DeleteAsync(_run.Id);
        if (!deleted.IsSuccess) { Message = deleted.Error; return; }
        await Shell.Current.GoToAsync("..");
    });

    /// <summary>Solo en caminadora: cambiar los tramos escritos.</summary>
    [RelayCommand]
    private Task EditAsync() => _run is { Kind: RunKind.Treadmill }
        ? Shell.Current.GoToAsync("runtreadmill", new Dictionary<string, object> { ["id"] = _run.Id })
        : Task.CompletedTask;
}
