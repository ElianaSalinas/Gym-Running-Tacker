using GymTracker.App.Features.Settings.Views;

namespace GymTracker.App;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
		Routing.RegisterRoute("settings", typeof(SettingsPage));
	}
}
