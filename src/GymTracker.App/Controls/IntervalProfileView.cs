using GymTracker.Core.Running;
using GymTracker.Core.Units;

namespace GymTracker.App.Controls;

/// <summary>
/// Perfil de una carrera en caminadora: un bloque por tramo, tan ancho como su duración y tan alto
/// como su velocidad, con la velocidad escrita encima. Es el "dibujo" que sustituye a la ruta.
/// </summary>
public sealed class IntervalProfileView : GraphicsView
{
    public static readonly BindableProperty TramosProperty = BindableProperty.Create(
        nameof(Tramos), typeof(IReadOnlyList<TreadmillTramo>), typeof(IntervalProfileView), null,
        propertyChanged: (b, _, _) => ((IntervalProfileView)b).Invalidate());

    public static readonly BindableProperty UnitProperty = BindableProperty.Create(
        nameof(Unit), typeof(DistanceUnit), typeof(IntervalProfileView), DistanceUnit.Km,
        propertyChanged: (b, _, _) => ((IntervalProfileView)b).Invalidate());

    public IReadOnlyList<TreadmillTramo>? Tramos { get => (IReadOnlyList<TreadmillTramo>?)GetValue(TramosProperty); set => SetValue(TramosProperty, value); }

    public DistanceUnit Unit { get => (DistanceUnit)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }

    public IntervalProfileView()
    {
        HeightRequest = 200;
        Drawable = new ProfileDrawable(this);
    }

    private sealed class ProfileDrawable(IntervalProfileView owner) : IDrawable
    {
        public void Draw(ICanvas canvas, RectF rect)
        {
            var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
            IntervalPainter.Paint(canvas, rect, owner.Tramos ?? [], owner.Unit,
                bar: dark ? Color.FromArgb("#F48FB1") : Color.FromArgb("#C2185B"),
                text: dark ? Colors.White : Color.FromArgb("#212121"),
                muted: dark ? Color.FromArgb("#B0B0B0") : Color.FromArgb("#505050"),
                fontSize: 12, padding: 8);
        }
    }
}

/// <summary>Dibujo del perfil de tramos, compartido por la pantalla y la imagen PNG.</summary>
public static class IntervalPainter
{
    public static void Paint(ICanvas canvas, RectF rect, IReadOnlyList<TreadmillTramo> tramos, DistanceUnit unit,
        Color bar, Color text, Color muted, float fontSize, float padding)
    {
        var total = tramos.Sum(t => t.Seconds);
        var speeds = tramos.Select(t => TreadmillMath.Speed(t.Seconds, t.DistanceM, unit) ?? 0).ToList();
        var max = speeds.DefaultIfEmpty(0).Max();
        if (total <= 0 || max <= 0) return;

        var labelHeight = fontSize * 1.6f;
        var area = new RectF(rect.X + padding, rect.Y + padding + labelHeight, rect.Width - 2 * padding, rect.Height - 2 * padding - 2 * labelHeight);
        var min = speeds.Where(s => s > 0).DefaultIfEmpty(0).Min();
        // La base no empieza en 0 para que se note la diferencia entre 9 y 10 km/h, pero ningún bloque queda plano.
        var floor = Math.Max(0, min - (max - min) * 0.6 - max * 0.15);
        var gap = tramos.Count > 1 ? Math.Min(6f, area.Width / tramos.Count * 0.08f) : 0;

        var x = area.X;
        for (var i = 0; i < tramos.Count; i++)
        {
            var width = (float)(tramos[i].Seconds / total * area.Width);
            var h = (float)((speeds[i] - floor) / (max - floor) * area.Height);
            var top = area.Bottom - h;
            canvas.FillColor = bar.WithAlpha(0.35f + 0.65f * (float)((speeds[i] - floor) / (max - floor)));
            canvas.FillRoundedRectangle(x + gap / 2, top, Math.Max(1, width - gap), h, Math.Min(6, width / 4));

            // Velocidad encima del bloque y minutos debajo, si caben.
            if (width >= fontSize * 2.6f)
            {
                canvas.Font = Microsoft.Maui.Graphics.Font.DefaultBold;
                canvas.FontColor = text;
                canvas.FontSize = fontSize;
                canvas.DrawString(speeds[i].ToString("0.#"), x, top - labelHeight, width, labelHeight, HorizontalAlignment.Center, VerticalAlignment.Center);
                canvas.Font = Microsoft.Maui.Graphics.Font.Default;
                canvas.FontColor = muted;
                canvas.DrawString($"{Math.Round(tramos[i].Seconds / 60):0}′", x, area.Bottom, width, labelHeight, HorizontalAlignment.Center, VerticalAlignment.Center);
            }
            x += width;
        }
    }
}
