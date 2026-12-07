using GymTracker.App.Features.Running;
using GymTracker.App.Features.Progress;
using GymTracker.App.Features.Activity.Views;
using GymTracker.App.Features.Body.Views;
using GymTracker.App.Features.Nutrition.Views;
using GymTracker.App.Features.Settings.Views;
using GymTracker.App.Features.Workout.Views;

namespace GymTracker.App;

public partial class AppShell : Shell
{
	/// <summary>Última pestaña visitada que no sea "Registrar", para volver si se cancela.</summary>
	public static string LastTabRoute { get; private set; } = "//home";

	public AppShell()
	{
		InitializeComponent();
		Routing.RegisterRoute("settings", typeof(SettingsPage));
		Routing.RegisterRoute("logmetric", typeof(LogMetricPage));
		Routing.RegisterRoute("metricdetail", typeof(MetricDetailPage));
		Routing.RegisterRoute("charts", typeof(ChartsPage));
		Routing.RegisterRoute("run", typeof(RunHomePage));
		Routing.RegisterRoute("runactive", typeof(RunActivePage));
		Routing.RegisterRoute("runsummary", typeof(RunSummaryPage));
		Routing.RegisterRoute("runtreadmill", typeof(RunTreadmillPage));
		Routing.RegisterRoute("custommeasurement", typeof(CustomMeasurementPage));
		Routing.RegisterRoute("licenses", typeof(LicensesPage));
		Routing.RegisterRoute("library", typeof(ExerciseLibraryPage));
		Routing.RegisterRoute("exercise", typeof(ExerciseDetailPage));
		Routing.RegisterRoute("exerciseedit", typeof(ExerciseEditPage));
		Routing.RegisterRoute("routine", typeof(RoutinePage));
		Routing.RegisterRoute("routineday", typeof(RoutineDayPage));
		Routing.RegisterRoute("routineexercise", typeof(RoutineExercisePage));
		Routing.RegisterRoute("session", typeof(ActiveSessionPage));
		Routing.RegisterRoute("history", typeof(SessionHistoryPage));
		Routing.RegisterRoute("sessionsummary", typeof(SessionSummaryPage));
		Routing.RegisterRoute("foodsearch", typeof(FoodSearchPage));
		Routing.RegisterRoute("foodentry", typeof(FoodEntryPage));
		Routing.RegisterRoute("foodedit", typeof(FoodEditPage));
		Routing.RegisterRoute("nutritiongoals", typeof(NutritionGoalsPage));
		Routing.RegisterRoute("activity", typeof(ActivityPage));
	}

	protected override void OnNavigated(ShellNavigatedEventArgs args)
	{
		base.OnNavigated(args);
		var location = args.Current?.Location.OriginalString ?? "";
		var tab = "//" + location.TrimStart('/').Split('/')[0];
		if (tab != "//register" && tab != "//") LastTabRoute = tab;
	}
}
