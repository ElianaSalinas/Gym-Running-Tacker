using GymTracker.App.Features.Nutrition.ViewModels;

namespace GymTracker.App.Features.Nutrition.Views;

public partial class NutritionGoalsPage : ContentPage
{
    private readonly NutritionGoalsViewModel _vm;

    public NutritionGoalsPage(NutritionGoalsViewModel vm)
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
