using GymTracker.App.Features.Nutrition.ViewModels;

namespace GymTracker.App.Features.Nutrition.Views;

public partial class FoodEditPage : ContentPage
{
    private readonly FoodEditViewModel _vm;

    public FoodEditPage(FoodEditViewModel vm)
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
