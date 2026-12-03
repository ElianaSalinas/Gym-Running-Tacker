using Microsoft.Extensions.DependencyInjection;

namespace GymTracker.App;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
		UserAppTheme = AppTheme.Dark; // oscuro por defecto (sección 9); el perfil lo cambia
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(new AppShell());
	}
}