using GymTracker.App.Features.Workout.ViewModels;

namespace GymTracker.App.Features.Workout.Views;

public partial class ExerciseEditPage : ContentPage
{
    private readonly ExerciseEditViewModel _vm;

    public ExerciseEditPage(ExerciseEditViewModel vm)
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
