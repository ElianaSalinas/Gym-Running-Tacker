namespace GymTracker.App.Features.Running;

public partial class RunTreadmillPage : ContentPage
{
    private readonly RunTreadmillViewModel _vm;

    public RunTreadmillPage(RunTreadmillViewModel vm)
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
