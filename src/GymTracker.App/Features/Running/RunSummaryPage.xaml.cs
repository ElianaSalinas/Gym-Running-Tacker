namespace GymTracker.App.Features.Running;

public partial class RunSummaryPage : ContentPage
{
    private readonly RunSummaryViewModel _vm;

    public RunSummaryPage(RunSummaryViewModel vm)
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
