using GymTracker.Core.Entities;

namespace GymTracker.App.Services;

public static class ThemeService
{
    public static void Apply(ThemePreference preference)
    {
        if (Application.Current is null) return;
        Application.Current.UserAppTheme = preference switch
        {
            ThemePreference.Light => AppTheme.Light,
            ThemePreference.Dark => AppTheme.Dark,
            _ => AppTheme.Unspecified,
        };
    }
}
