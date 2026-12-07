using GymTracker.App.Features.Workout.ViewModels;

namespace GymTracker.App.Features.Workout.Views;

public partial class WorkoutHomePage : ContentPage
{
    private readonly WorkoutHomeViewModel _vm;

    public WorkoutHomePage(WorkoutHomeViewModel vm)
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
