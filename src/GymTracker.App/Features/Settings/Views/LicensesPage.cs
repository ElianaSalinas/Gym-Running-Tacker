namespace GymTracker.App.Features.Settings.Views;

/// <summary>Avisos de licencia de los datos de terceros incluidos en la app.</summary>
public sealed class LicensesPage : ContentPage
{
    private readonly Label _text = new() { FontSize = 13 };

    public LicensesPage()
    {
        Title = "Licencias";
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 20, Children = { _text } } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_text.Text is { Length: > 0 }) return;
        await using var stream = await FileSystem.OpenAppPackageFileAsync("licenses/licencias.txt");
        using var reader = new StreamReader(stream);
        _text.Text = await reader.ReadToEndAsync();
    }
}
