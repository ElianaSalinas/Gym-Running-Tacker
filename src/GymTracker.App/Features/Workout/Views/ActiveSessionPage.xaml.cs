using GymTracker.App.Features.Workout.ViewModels;

namespace GymTracker.App.Features.Workout.Views;

public partial class ActiveSessionPage : ContentPage
{
    private readonly ActiveSessionViewModel _vm;

    public ActiveSessionPage(ActiveSessionViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
        _vm.StartTicking();
    }

    protected override void OnDisappearing()
    {
        _vm.StopTicking();
        base.OnDisappearing();
    }
}
