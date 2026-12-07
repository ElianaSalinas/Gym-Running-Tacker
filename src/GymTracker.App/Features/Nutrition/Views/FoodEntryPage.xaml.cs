using GymTracker.App.Features.Nutrition.ViewModels;

namespace GymTracker.App.Features.Nutrition.Views;

public partial class FoodEntryPage : ContentPage
{
    private readonly FoodEntryViewModel _vm;

    public FoodEntryPage(FoodEntryViewModel vm)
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
