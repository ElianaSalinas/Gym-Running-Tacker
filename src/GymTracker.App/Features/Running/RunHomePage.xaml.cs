namespace GymTracker.App.Features.Running;

public partial class RunHomePage : ContentPage
{
    private readonly RunHomeViewModel _vm;

    public RunHomePage(RunHomeViewModel vm)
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
