using GymTracker.App.Features.Workout.ViewModels;

namespace GymTracker.App.Features.Workout.Views;

public partial class SessionSummaryPage : ContentPage
{
    private readonly SessionSummaryViewModel _vm;

    public SessionSummaryPage(SessionSummaryViewModel vm)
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
