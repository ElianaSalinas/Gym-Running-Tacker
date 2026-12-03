using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Storage;
using GymTracker.App.Features.Dashboard.ViewModels;
using GymTracker.App.Features.Dashboard.Views;
using GymTracker.App.Features.Settings.ViewModels;
using GymTracker.App.Features.Settings.Views;
using GymTracker.App.Features.Shared;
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
		builder.Services.AddSingleton<IBackupService, BackupService>();
		builder.Services.AddSingleton<TrashMaintenance>();
		builder.Services.AddSingleton(FileSaver.Default);
		builder.Services.AddSingleton(FilePicker.Default);

		// Pantallas
		builder.Services.AddTransient<HomeViewModel>();
		builder.Services.AddTransient<HomePage>();
		builder.Services.AddTransient<SettingsViewModel>();
		builder.Services.AddTransient<SettingsPage>();
		builder.Services.AddTransient<WorkoutPage>();
		builder.Services.AddTransient<NutritionPage>();
		builder.Services.AddTransient<ProgressPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
