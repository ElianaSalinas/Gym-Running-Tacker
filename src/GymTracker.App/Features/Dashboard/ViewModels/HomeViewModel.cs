using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymTracker.App.Services;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Data;

namespace GymTracker.App.Features.Dashboard.ViewModels;

public partial class HomeViewModel(IRepository<UserProfile> profiles, TrashMaintenance trash) : ObservableObject
{
    private static bool _maintenanceDone;

    [ObservableProperty]
    public partial string Greeting { get; set; } = "Hola";

    [ObservableProperty]
    public partial bool HasProfile { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (!_maintenanceDone)
        {
            _maintenanceDone = true;
            await trash.PurgeExpiredAsync();
        }

        var result = await profiles.ListAsync();
        if (!result.IsSuccess)
        {
            Error = $"No se pudo abrir la base de datos: {result.Error}";
            return;
        }

        var profile = result.Value!.FirstOrDefault();
        HasProfile = profile is not null && !string.IsNullOrWhiteSpace(profile.Name);
        Greeting = HasProfile ? $"Hola, {profile!.Name}" : "Hola";
        if (profile is not null) ThemeService.Apply(profile.Theme);
    }

    [RelayCommand]
    private Task OpenSettingsAsync() => Shell.Current.GoToAsync("settings");
}
