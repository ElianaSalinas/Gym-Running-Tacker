using GymTracker.App.Features.Workout.ViewModels;

namespace GymTracker.App.Features.Workout.Views;

public partial class RoutinePage : ContentPage
{
    private readonly RoutineViewModel _vm;

    public RoutinePage(RoutineViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }

    // Guarda nombre y notas al salir (a un día o atrás).
    protected override async void OnDisappearing()
    {
        base.OnDisappearing();
        await _vm.SaveCommand.ExecuteAsync(null);
    }

    private async void OnReorderCompleted(object? sender, EventArgs e) => await _vm.SaveDayOrderAsync();
}
