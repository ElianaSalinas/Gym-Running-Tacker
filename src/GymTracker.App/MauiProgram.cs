using GymTracker.App.Features.Running;
using GymTracker.Data.Running;
using GymTracker.App.Features.Progress;
using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Storage;
using GymTracker.App.Features.Activity.ViewModels;
using GymTracker.App.Features.Activity.Views;
using GymTracker.App.Features.Body.ViewModels;
using GymTracker.Data.Activity;
using GymTracker.App.Features.Body.Views;
using GymTracker.App.Features.Dashboard.ViewModels;
using GymTracker.App.Features.Dashboard.Views;
using GymTracker.App.Features.Settings.ViewModels;
using GymTracker.App.Features.Settings.Views;
using GymTracker.App.Features.Register;
using GymTracker.App.Features.Nutrition.ViewModels;
using GymTracker.App.Features.Nutrition.Views;
using GymTracker.Data.Nutrition;
using GymTracker.App.Features.Workout.ViewModels;
using GymTracker.App.Features.Workout.Views;
using GymTracker.Data.Training;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Data;
using GymTracker.Data.Backup;
using Microsoft.Extensions.Logging;

namespace GymTracker.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseMauiCommunityToolkit()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		// Datos
		builder.Services.AddSingleton<IClock, SystemClock>();
		builder.Services.AddSingleton<IDatabaseKeyProvider, SecureStorageKeyProvider>();
		builder.Services.AddSingleton(sp => new AppDatabase(
			Path.Combine(FileSystem.AppDataDirectory, "gymtracker.db3"),
			sp.GetRequiredService<IDatabaseKeyProvider>()));
		builder.Services.AddSingleton(typeof(IRepository<>), typeof(SqliteRepository<>));
		builder.Services.AddSingleton<IBodyMetricRepository, BodyMetricRepository>();
		builder.Services.AddSingleton<IBackupService, BackupService>();
		builder.Services.AddSingleton<ProfileService>();
		builder.Services.AddSingleton<TrashMaintenance>();
		builder.Services.AddSingleton<IExerciseRepository, ExerciseRepository>();
		builder.Services.AddSingleton<IRoutineRepository, RoutineRepository>();
		builder.Services.AddSingleton<ISessionRepository, SessionRepository>();
		builder.Services.AddSingleton<IRestTimer, AndroidRestTimer>();
		builder.Services.AddSingleton<ExerciseSeeder>();
		builder.Services.AddSingleton<StartupTasks>();
		builder.Services.AddSingleton<SessionLauncher>();
		builder.Services.AddSingleton<INutritionRepository, NutritionRepository>();
		builder.Services.AddSingleton<IActivityRepository, ActivityRepository>();
		builder.Services.AddSingleton<IHealthDataSource, HealthConnectSource>();
		builder.Services.AddSingleton<ActivitySync>();
		builder.Services.AddSingleton<ProgressData>();
		builder.Services.AddSingleton<ExerciseMedia>();
		builder.Services.AddSingleton<IRunRepository, RunRepository>();
		builder.Services.AddSingleton<IRunTracker, AndroidRunTracker>();
		builder.Services.AddSingleton<FoodSearchSettings>();
		builder.Services.AddSingleton(_ =>
		{
			// Sin datos personales: solo el nombre de la app, como pide Open Food Facts.
			var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
			http.DefaultRequestHeaders.UserAgent.ParseAdd("GymRunningTracker/0.1 (Android; app personal sin cuenta)");
			return http;
		});
		builder.Services.AddSingleton<IRemoteFoodSource>(sp => new UsdaFoodSource(
			sp.GetRequiredService<HttpClient>(), sp.GetRequiredService<FoodSearchSettings>().GetUsdaKeyAsync));
		builder.Services.AddSingleton<IRemoteFoodSource>(sp => new OpenFoodFactsSource(sp.GetRequiredService<HttpClient>()));
		builder.Services.AddSingleton(FileSaver.Default);
		builder.Services.AddSingleton(FilePicker.Default);

		// Pantallas
		builder.Services.AddTransient<HomeViewModel>();
		builder.Services.AddTransient<HomePage>();
		builder.Services.AddTransient<SettingsViewModel>();
		builder.Services.AddTransient<SettingsPage>();
		builder.Services.AddTransient<NutritionViewModel>();
		builder.Services.AddTransient<NutritionPage>();
		builder.Services.AddTransient<FoodSearchViewModel>();
		builder.Services.AddTransient<FoodSearchPage>();
		builder.Services.AddTransient<FoodEntryViewModel>();
		builder.Services.AddTransient<FoodEntryPage>();
		builder.Services.AddTransient<FoodEditViewModel>();
		builder.Services.AddTransient<FoodEditPage>();
		builder.Services.AddTransient<NutritionGoalsViewModel>();
		builder.Services.AddTransient<NutritionGoalsPage>();
		builder.Services.AddTransient<LicensesPage>();
		builder.Services.AddTransient<WorkoutHomeViewModel>();
		builder.Services.AddTransient<WorkoutHomePage>();
		builder.Services.AddTransient<ExerciseLibraryViewModel>();
		builder.Services.AddTransient<ExerciseLibraryPage>();
		builder.Services.AddTransient<ExerciseDetailViewModel>();
		builder.Services.AddTransient<ExerciseDetailPage>();
		builder.Services.AddTransient<ExerciseEditViewModel>();
		builder.Services.AddTransient<ExerciseEditPage>();
		builder.Services.AddTransient<RoutineViewModel>();
		builder.Services.AddTransient<RoutinePage>();
		builder.Services.AddTransient<RoutineDayViewModel>();
		builder.Services.AddTransient<RoutineDayPage>();
		builder.Services.AddTransient<RoutineExerciseViewModel>();
		builder.Services.AddTransient<RoutineExercisePage>();
		builder.Services.AddTransient<ActiveSessionViewModel>();
		builder.Services.AddTransient<ActiveSessionPage>();
		builder.Services.AddTransient<SessionHistoryViewModel>();
		builder.Services.AddTransient<SessionHistoryPage>();
		builder.Services.AddTransient<SessionSummaryViewModel>();
		builder.Services.AddTransient<SessionSummaryPage>();
		builder.Services.AddTransient<ActivityViewModel>();
		builder.Services.AddTransient<ActivityPage>();
		builder.Services.AddTransient<RegisterPage>();
		builder.Services.AddTransient<RunHomeViewModel>();
		builder.Services.AddTransient<RunHomePage>();
		builder.Services.AddTransient<RunActiveViewModel>();
		builder.Services.AddTransient<RunActivePage>();
		builder.Services.AddTransient<RunSummaryViewModel>();
		builder.Services.AddTransient<RunSummaryPage>();
		builder.Services.AddTransient<RunTreadmillViewModel>();
		builder.Services.AddTransient<RunTreadmillPage>();
		builder.Services.AddTransient<ChartsViewModel>();
		builder.Services.AddTransient<ChartsPage>();
		builder.Services.AddTransient<BodyViewModel>();
		builder.Services.AddTransient<BodyPage>();
		builder.Services.AddTransient<MetricDetailViewModel>();
		builder.Services.AddTransient<MetricDetailPage>();
		builder.Services.AddTransient<LogMetricViewModel>();
		builder.Services.AddTransient<LogMetricPage>();
		builder.Services.AddTransient<CustomMeasurementViewModel>();
		builder.Services.AddTransient<CustomMeasurementPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
