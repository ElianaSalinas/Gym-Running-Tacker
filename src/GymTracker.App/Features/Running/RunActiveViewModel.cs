using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Running;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Running;

/// <summary>Carrera en vivo: tiempo, distancia, ritmos, pasos y ruta. Pausar, reanudar, terminar.</summary>
public partial class RunActiveViewModel(IRunTracker tracker, ProfileService profiles) : ObservableObject
{
    private DistanceUnit _unit;

    [ObservableProperty]
    public partial string Time { get; set; } = "0:00";

    [ObservableProperty]
    public partial string Distance { get; set; } = "0.00";

    [ObservableProperty]
    public partial string DistanceUnitLabel { get; set; } = "km";

    [ObservableProperty]
    public partial string CurrentPace { get; set; } = "—";

    [ObservableProperty]
    public partial string AveragePace { get; set; } = "—";

    [ObservableProperty]
    public partial string Steps { get; set; } = "—";

    [ObservableProperty]
    public partial string Cadence { get; set; } = "—";

    [ObservableProperty]
    public partial string Gps { get; set; } = "Buscando señal GPS…";

    [ObservableProperty]
    public partial bool IsPaused { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<GeoSample> Points { get; set; } = [];

    public async Task AttachAsync()
    {
        _unit = (await profiles.GetAsync()).DistanceUnit;
        DistanceUnitLabel = UnitConverter.Label(_unit);
        await tracker.ResumeActiveAsync();
        if (tracker.Current is null) { await Shell.Current.GoToAsync(".."); return; }
        tracker.Updated += OnUpdated;
        OnUpdated(tracker.Current);
    }

    public void Detach() => tracker.Updated -= OnUpdated;

    private void OnUpdated(RunLive live)
    {
        Time = RunMath.FormatDuration(live.ElapsedSeconds);
        Distance = RunText.Number(live.DistanceM, _unit);
        CurrentPace = live.Paused ? "—" : RunText.Pace(live.CurrentPaceSecondsPerKm, _unit);
        AveragePace = RunText.AveragePace(live.MovingSeconds, live.DistanceM, _unit);
        Steps = live.Steps > 0 ? RunText.Steps(live.Steps) : "—";
        Cadence = RunText.Cadence(live.Steps, live.MovingSeconds);
        IsPaused = live.Paused;
        Gps = live.Paused ? "En pausa"
            : live.HasFix ? $"GPS listo{(live.AccuracyM is { } a ? $" · ±{a:0} m" : "")}"
            : live.AccuracyM is { } acc ? $"Señal GPS débil (±{acc:0} m)…"
            : "Buscando señal GPS…";
        if (live.Points.Count != Points.Count) Points = live.Points;
    }

    [RelayCommand]
    private void Pause() => tracker.Pause();

    [RelayCommand]
    private void Resume() => tracker.Resume();

    [RelayCommand]
    private async Task FinishAsync()
    {
        if (!await Shell.Current.DisplayAlertAsync("Terminar carrera", "¿Terminar y guardar la carrera?", "Terminar", "Seguir")) return;
        var done = await tracker.FinishAsync();
        if (!done.IsSuccess) { Gps = done.Error!; return; }
        Detach();
        await Shell.Current.GoToAsync("../runsummary", new Dictionary<string, object> { ["id"] = done.Value!.Id });
    }

    [RelayCommand]
    private async Task DiscardAsync()
    {
        if (!await Shell.Current.DisplayAlertAsync("Descartar carrera",
                "Se borra esta carrera (queda 30 días en la papelera).", "Descartar", "Cancelar")) return;
        Detach();
        await tracker.DiscardAsync();
        await Shell.Current.GoToAsync("..");
    }
}
