using GymTracker.App.Services;

namespace GymTracker.App.Controls;

/// <summary>
/// Animación de un ejercicio del catálogo. Se descarga al mostrarse (ver <see cref="ExerciseMedia"/>).
/// Mientras tanto, o si no tiene, muestra un recuadro neutro con una mancuerna.
/// Con <see cref="TapToPause"/>, tocarla la pausa o la reanuda (en listas, el toque es de la fila).
/// </summary>
public sealed class ExerciseAnimation : Grid
{
    public static readonly BindableProperty MediaIdProperty = BindableProperty.Create(
        nameof(MediaId), typeof(string), typeof(ExerciseAnimation), "", propertyChanged: (b, _, _) => ((ExerciseAnimation)b).Load());

    public static readonly BindableProperty SizeProperty = BindableProperty.Create(
        nameof(Size), typeof(double), typeof(ExerciseAnimation), 64.0, propertyChanged: (b, _, n) => ((ExerciseAnimation)b).Resize((double)n));

    public static readonly BindableProperty TapToPauseProperty = BindableProperty.Create(
        nameof(TapToPause), typeof(bool), typeof(ExerciseAnimation), false, propertyChanged: (b, _, n) => ((ExerciseAnimation)b).SetTap((bool)n));

    public bool TapToPause { get => (bool)GetValue(TapToPauseProperty); set => SetValue(TapToPauseProperty, value); }

    public string MediaId { get => (string)GetValue(MediaIdProperty); set => SetValue(MediaIdProperty, value); }
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

    private readonly Image _image = new() { Aspect = Aspect.AspectFit, IsAnimationPlaying = true };
    private readonly Label _placeholder = new()
    {
        Text = "🏋",
        FontSize = 24,
        HorizontalOptions = LayoutOptions.Center,
        VerticalOptions = LayoutOptions.Center,
        TextColor = Color.FromArgb("#6E6E6E"),
    };

    public ExerciseAnimation()
    {
        // Los GIF tienen fondo blanco: el recuadro también, para que se vean igual en tema oscuro.
        BackgroundColor = Colors.White;
        Add(_placeholder);
        Add(_image);
        Resize(Size);
        _tap.Tapped += (_, _) => _image.IsAnimationPlaying = !_image.IsAnimationPlaying;
        SemanticProperties.SetDescription(this, "Animación del ejercicio");
    }

    private readonly TapGestureRecognizer _tap = new();

    private void SetTap(bool on)
    {
        GestureRecognizers.Remove(_tap);
        if (on) GestureRecognizers.Add(_tap);
    }

    private void Resize(double size)
    {
        WidthRequest = size;
        HeightRequest = size;
        _placeholder.FontSize = Math.Max(16, size / 3);
    }

    private async void Load()
    {
        var id = MediaId;
        _image.Source = null;
        _placeholder.IsVisible = true;
        if (string.IsNullOrEmpty(id) || ExerciseMedia.Current is not { } media) return;

        var path = media.CachedPath(id) ?? await media.GetAsync(id);
        // En listas la celda se recicla: si ya muestra otro ejercicio, no pisarlo.
        if (path is null || id != MediaId) return;
        _image.Source = ImageSource.FromFile(path);
        _image.IsAnimationPlaying = true;
        _placeholder.IsVisible = false;
    }
}
