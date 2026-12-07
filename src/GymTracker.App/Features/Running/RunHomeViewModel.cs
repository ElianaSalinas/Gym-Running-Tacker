using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;

namespace GymTracker.App.Features.Running;

public sealed record RunRow(Guid Id, string When, string Distance, string Detail);

/// <summary>Correr: empezar una carrera, volver a la que está en curso e historial.</summary>
public partial class RunHomeViewModel(IRunRepository runs, IRunTracker tracker, ProfileService profiles) : ObservableObject
{
    public ObservableCollection<RunRow> History { get; } = [];

    [ObservableProperty]
    public partial bool HasActive { get; set; }

    [ObservableProperty]
    public partial string Totals { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var profile = await profiles.GetAsync();
        HasActive = (await runs.GetActiveAsync()).Value is not null;
        var list = await runs.ListFinishedAsync();
        if (!list.IsSuccess) { Error = list.Error; return; }
        History.Clear();
        foreach (var r in list.Value!)
            History.Add(new RunRow(r.Id, (r.Kind == Core.Entities.RunKind.Treadmill ? "Caminadora · " : "") + RunText.When(r.StartedAt),
                RunText.Distance(r.DistanceM, profile.DistanceUnit),
                $"{Core.Running.RunMath.FormatDuration(r.MovingSeconds)} · {RunText.AveragePace(r.MovingSeconds, r.DistanceM, profile.DistanceUnit)}"));

        var since = DateTime.UtcNow.AddDays(-7);
        var week = list.Value!.Where(r => r.StartedAt >= since).ToList();
        Totals = list.Value!.Count == 0
            ? "Aún no has registrado ninguna carrera."
            : $"Últimos 7 días: {week.Count} {(week.Count == 1 ? "carrera" : "carreras")} · {RunText.Distance(week.Sum(r => r.DistanceM), profile.DistanceUnit)}";
    }

    [RelayCommand]
    private async Task StartAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            if (await tracker.EnsureReadyAsync() is { } problem) { Error = problem; return; }
            var started = await tracker.StartAsync();
            if (!started.IsSuccess) { Error = started.Error; return; }
            Error = null;
            await Shell.Current.GoToAsync("runactive");
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private Task TreadmillAsync() => Shell.Current.GoToAsync("runtreadmill");

    [RelayCommand]
    private Task ContinueAsync() => Shell.Current.GoToAsync("runactive");

    [RelayCommand]
    private Task OpenAsync(RunRow row) =>
        Shell.Current.GoToAsync("runsummary", new Dictionary<string, object> { ["id"] = row.Id });
}
