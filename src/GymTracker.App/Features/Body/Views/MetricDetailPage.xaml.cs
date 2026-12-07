using GymTracker.App.Features.Body.ViewModels;

namespace GymTracker.App.Features.Body.Views;

public partial class MetricDetailPage : ContentPage
{
    private readonly MetricDetailViewModel _vm;

    public MetricDetailPage(MetricDetailViewModel vm)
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
