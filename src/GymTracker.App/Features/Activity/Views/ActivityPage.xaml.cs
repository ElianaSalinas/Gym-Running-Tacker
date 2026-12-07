using GymTracker.App.Features.Activity.ViewModels;

namespace GymTracker.App.Features.Activity.Views;

public partial class ActivityPage : ContentPage
{
    private readonly ActivityViewModel _vm;

    public ActivityPage(ActivityViewModel vm)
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
