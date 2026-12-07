namespace GymTracker.App.Features.Shared;

/// <summary>Estado vacío para las pestañas cuyos módulos aún no están construidos.</summary>
public abstract class ComingSoonPage : ContentPage
{
    protected ComingSoonPage(string title, string message)
    {
        Title = title;
        Content = new VerticalStackLayout
        {
            Padding = 24,
            Spacing = 12,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = title, FontSize = 24, FontFamily = "OpenSansSemibold", HorizontalTextAlignment = TextAlignment.Center },
                new Label { Text = message, FontSize = 16, HorizontalTextAlignment = TextAlignment.Center },
            },
        };
    }
}
