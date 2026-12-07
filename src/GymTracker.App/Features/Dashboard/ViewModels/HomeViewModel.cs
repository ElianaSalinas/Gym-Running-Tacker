using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Features.Body;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Body;
using GymTracker.App.Features.Activity.ViewModels;
using GymTracker.App.Features.Nutrition.ViewModels;
using GymTracker.App.Features.Workout.ViewModels;
using GymTracker.Core.Nutrition;
using GymTracker.Core.Progress;
using GymTracker.App.Features.Progress;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Dashboard.ViewModels;

public partial class HomeViewModel(
    ProfileService profiles,
    IBodyMetricRepository metrics,
    ISessionRepository sessions,
    INutritionRepository nutrition,
    IActivityRepository activity,
    ActivitySync activitySync,
    ProgressData progress,
    IRunRepository runs,
    IRunTracker runTracker,
    StartupTasks startup) : ObservableObject
{
    private Guid? _activeId;

    [ObservableProperty]
    public partial string? ActiveSession { get; set; }

    [ObservableProperty]
    public partial string TodaySteps { get; set; } = "";

    [ObservableProperty]
    public partial double TodayStepsProgress { get; set; }

    [ObservableProperty]
    public partial string TodayStepsDetail { get; set; } = "";

    [ObservableProperty]
    public partial string TodayKcal { get; set; } = "";

    [ObservableProperty]
    public partial double TodayKcalProgress { get; set; }

    [ObservableProperty]
    public partial string TodayMacros { get; set; } = "";

    [ObservableProperty]
    public partial string TodayWater { get; set; } = "";

    [ObservableProperty]
    public partial double TodayWaterProgress { get; set; }

    [ObservableProperty]
    public partial string WeekWorkouts { get; set; } = "";

    [ObservableProperty]
    public partial string WeekKcal { get; set; } = "";

    [ObservableProperty]
    public partial string WeekSteps { get; set; } = "";

    [ObservableProperty]
    public partial string WeekRuns { get; set; } = "";

    [ObservableProperty]
    public partial bool HasActiveRun { get; set; }

    [ObservableProperty]
    public partial string WeightUnit { get; set; } = "";

    [ObservableProperty]
    public partial string LastWorkout { get; set; } = "Aún no has registrado ningún entreno.";

    [ObservableProperty]
    public partial string Greeting { get; set; } = "Hola";

    [ObservableProperty]
    public partial bool HasProfile { get; set; }

    [ObservableProperty]
    public partial WeightSummary? Weight { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (await startup.EnsureAsync() is { } startupError)
        {
            Error = startupError;
            return;
        }

        var profile = await profiles.GetAsync();
        HasProfile = !string.IsNullOrWhiteSpace(profile.Name);
        Greeting = HasProfile ? $"Hola, {profile.Name}" : "Hola";
        ThemeService.Apply(profile.Theme);

        var weights = await metrics.ListForTypeAsync(MeasurementCatalog.WeightId, DateTime.UtcNow.AddDays(-90));
        if (!weights.IsSuccess) { Error = weights.Error; return; }
        Error = null;
        Weight = WeightSummary.Build(profile, weights.Value!);
        WeightUnit = UnitConverter.Label(profile.WeightUnit);

        if ((await nutrition.GetDayAsync(DateTime.Today)).Value is { } today)
        {
            var total = NutritionMath.Total(today.Logs);
            var water = today.Water.Sum(w => w.Ml);
            TodayKcal = $"{NutritionText.Kcal(total.Kcal)} / {NutritionText.Kcal(today.Goal.Kcal)} kcal";
            TodayKcalProgress = NutritionText.Ratio(total.Kcal, today.Goal.Kcal);
            TodayMacros = $"P {NutritionText.Grams(total.Protein)} · C {NutritionText.Grams(total.Carbs)} · G {NutritionText.Grams(total.Fat)}";
            TodayWater = $"Agua {NutritionText.Water(water, profile.WaterUnit)} / {NutritionText.Water(today.Goal.WaterMl, profile.WaterUnit)}";
            TodayWaterProgress = NutritionText.Ratio(water, today.Goal.WaterMl);
        }

        var (stepStatus, _) = await activitySync.SyncAsync();
        var steps = (await activity.GetDayAsync(DateTime.Today)).Value;
        TodaySteps = $"{ActivityText.Steps(steps?.Steps ?? 0)} / {ActivityText.Steps(profile.StepGoal)} pasos";
        TodayStepsProgress = Math.Clamp((steps?.Steps ?? 0) / (double)Math.Max(1, profile.StepGoal), 0, 1);
        TodayStepsDetail = steps is not null
            ? $"{ActivityText.Distance(steps.DistanceM, profile.DistanceUnit)} · {NumberText.Format(steps.ActiveKcal, 0)} kcal activas"
            : stepStatus == GymTracker.Core.Activity.HealthStatus.Ready ? "Sin pasos todavía hoy" : "Toca para conectar Health Connect o registrar a mano";

        await LoadWeekAsync(profile);

        // Si la app se cerró durante una carrera, se retoma el seguimiento.
        HasActiveRun = (await runs.GetActiveAsync()).Value is not null;
        if (HasActiveRun) await runTracker.ResumeActiveAsync();

        var active = (await sessions.GetActiveAsync()).Value;
        _activeId = active?.Id;
        ActiveSession = active is null ? null : $"Entreno en curso: {active.Name}";
        var last = (await sessions.ListHistoryAsync(1)).Value?.FirstOrDefault();
        if (last is not null)
            LastWorkout = $"{last.Name}\n{SessionText.When(last.StartedAt)} · {SessionText.Info(last, profile.WeightUnit)}";
    }

    /// <summary>Últimos 7 días frente a los 7 anteriores: cada cifra con su referencia (sección 9).</summary>
    private async Task LoadWeekAsync(GymTracker.Core.Entities.UserProfile profile)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var (from, to) = ChartMath.Range(ChartPeriod.Week, today);
        var (prevFrom, prevTo) = ChartMath.PreviousRange(ChartPeriod.Week, today);

        async Task<IReadOnlyList<GymTracker.Core.Body.DailyPoint>> Series(ChartMetric m) =>
            (await progress.DailyAsync(m, prevFrom, to, profile)).Value ?? [];

        static string Vs(double? pct) => pct is { } p ? $" · {NumberText.Signed(p, 0)} % vs semana anterior" : "";

        var volume = await Series(ChartMetric.Volume);
        var days = ChartMath.DaysWithData(volume, from, to);
        var total = ChartMath.Total(volume, from, to);
        var prevTotal = ChartMath.Total(volume, prevFrom, prevTo);
        WeekWorkouts = days == 0
            ? "Entrenos: ninguno todavía"
            : $"Entrenos: {days} {(days == 1 ? "día" : "días")} · {NumberText.Format(total, 0)} {UnitConverter.Label(profile.WeightUnit)}" +
              Vs(ChartMath.PercentChange(total, prevTotal > 0 ? prevTotal : null));

        var kcal = await Series(ChartMetric.Calories);
        WeekKcal = ChartMath.Average(kcal, from, to) is { } k
            ? $"Calorías: media {NutritionText.Kcal(k)} kcal/día" + Vs(ChartMath.PercentChange(k, ChartMath.Average(kcal, prevFrom, prevTo)))
            : "Calorías: sin comidas registradas";

        var running = await Series(ChartMetric.Running);
        var runKm = ChartMath.Total(running, from, to);
        var runDays = ChartMath.DaysWithData(running, from, to);
        WeekRuns = runDays == 0
            ? "Carreras: ninguna todavía"
            : $"Carreras: {runDays} {(runDays == 1 ? "día" : "días")} · {NumberText.Format(runKm, 1)} {UnitConverter.Label(profile.DistanceUnit)}" +
              Vs(ChartMath.PercentChange(runKm, ChartMath.Total(running, prevFrom, prevTo) is var p && p > 0 ? p : null));

        var steps = await Series(ChartMetric.Steps);
        WeekSteps = ChartMath.Average(steps, from, to) is { } s
            ? $"Pasos: media {ActivityText.Steps((long)Math.Round(s))}/día" + Vs(ChartMath.PercentChange(s, ChartMath.Average(steps, prevFrom, prevTo)))
            : "Pasos: sin datos";
    }

    [RelayCommand]
    private Task OpenRunAsync() => Shell.Current.GoToAsync("//workout/runactive");

    [RelayCommand]
    private Task OpenChartsAsync() => Shell.Current.GoToAsync("charts");

    [RelayCommand]
    private Task OpenActivityAsync() => Shell.Current.GoToAsync("activity");

    [RelayCommand]
    private Task OpenNutritionAsync() => Shell.Current.GoToAsync("//nutrition");

    [RelayCommand]
    private async Task OpenWorkoutAsync()
    {
        if (_activeId is { } id) await Shell.Current.GoToAsync("//workout/session", new Dictionary<string, object> { ["id"] = id });
        else await Shell.Current.GoToAsync("//workout");
    }

    [RelayCommand]
    private Task OpenSettingsAsync() => Shell.Current.GoToAsync("settings");

    [RelayCommand]
    private Task OpenProgressAsync() => Shell.Current.GoToAsync("//progress");
}
