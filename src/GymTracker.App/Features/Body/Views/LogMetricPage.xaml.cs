using GymTracker.App.Features.Body.ViewModels;

namespace GymTracker.App.Features.Body.Views;

public partial class LogMetricPage : ContentPage
{
    private readonly LogMetricViewModel _vm;

    public LogMetricPage(LogMetricViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
        ValueEntry.Focus();
    }
}
