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

/// <summary>Resumen de una carrera: ruta, cifras, parciales e imagen para compartir.</summary>
public partial class RunSummaryViewModel(IRunRepository runs, ProfileService profiles, IFileSaver fileSaver) : ObservableObject, IQueryAttributable
{
    private Guid _id;
    private RunSession? _run;
    private IReadOnlyList<GeoSample> _samples = [];
    private DistanceUnit _unit;

    public ObservableCollection<SplitRow> Splits { get; } = [];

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
        return (name, RunImage.Render(_run, _samples, _unit));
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

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (_run is null) return;
        if (!await Shell.Current.DisplayAlertAsync("Borrar carrera", "Se guarda 30 días en la papelera.", "Borrar", "Cancelar")) return;
        await runs.DeleteAsync(_run.Id);
        await Shell.Current.GoToAsync("..");
    }
}
