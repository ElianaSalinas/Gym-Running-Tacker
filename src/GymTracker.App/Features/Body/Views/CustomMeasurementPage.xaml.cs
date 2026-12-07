using GymTracker.App.Features.Body.ViewModels;

namespace GymTracker.App.Features.Body.Views;

public partial class CustomMeasurementPage : ContentPage
{
    private readonly CustomMeasurementViewModel _vm;

    public CustomMeasurementPage(CustomMeasurementViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Task.CompletedTask;
    }
}
