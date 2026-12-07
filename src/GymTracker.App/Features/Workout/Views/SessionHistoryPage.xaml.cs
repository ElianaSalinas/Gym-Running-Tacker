using GymTracker.App.Features.Workout.ViewModels;

namespace GymTracker.App.Features.Workout.Views;

public partial class SessionHistoryPage : ContentPage
{
    private readonly SessionHistoryViewModel _vm;

    public SessionHistoryPage(SessionHistoryViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }
}
