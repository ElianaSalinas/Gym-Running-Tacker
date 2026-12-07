using GymTracker.App.Features.Nutrition.ViewModels;

namespace GymTracker.App.Features.Nutrition.Views;

public partial class FoodSearchPage : ContentPage
{
    private readonly FoodSearchViewModel _vm;

    public FoodSearchPage(FoodSearchViewModel vm)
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
