using GymTracker.App.Features.Body.ViewModels;

namespace GymTracker.App.Features.Body.Views;

public partial class BodyPage : ContentPage
{
    private readonly BodyViewModel _vm;

    public BodyPage(BodyViewModel vm)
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
