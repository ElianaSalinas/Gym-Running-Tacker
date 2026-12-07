using GymTracker.App.Features.Workout.ViewModels;

namespace GymTracker.App.Features.Workout.Views;

public partial class RoutineDayPage : ContentPage
{
    private readonly RoutineDayViewModel _vm;

    public RoutineDayPage(RoutineDayViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }

    private async void OnReorderCompleted(object? sender, EventArgs e) => await _vm.SaveOrderAsync();
}
