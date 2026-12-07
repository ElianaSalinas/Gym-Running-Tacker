namespace GymTracker.App.Features.Running;

public partial class RunActivePage : ContentPage
{
    private readonly RunActiveViewModel _vm;

    public RunActivePage(RunActiveViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.AttachAsync();
    }

    protected override void OnDisappearing()
    {
        _vm.Detach();
        base.OnDisappearing();
    }
}
