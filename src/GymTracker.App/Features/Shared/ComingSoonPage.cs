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

public sealed class WorkoutPage() : ComingSoonPage("Entrenar",
    "Aquí estarán tus rutinas, la sesión activa y el historial. Llega en los módulos 3 y 4.");

public sealed class NutritionPage() : ComingSoonPage("Nutrición",
    "Aquí estará tu diario de comidas y el agua. Llega en el módulo 5.");

public sealed class ProgressPage() : ComingSoonPage("Progreso",
    "Aquí verás tu peso, medidas y gráficos. Llega en los módulos 2 y 7.");
