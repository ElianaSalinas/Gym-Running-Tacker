using GymTracker.Core.Running;

namespace GymTracker.App.Controls;

/// <summary>Forma de la ruta en rosa, sin mapa: inicio con un aro y final con un punto relleno.</summary>
public sealed class RouteView : GraphicsView
{
    public static readonly BindableProperty PointsProperty = BindableProperty.Create(
        nameof(Points), typeof(IReadOnlyList<GeoSample>), typeof(RouteView), null, propertyChanged: (b, _, _) => ((RouteView)b).Invalidate());

    public IReadOnlyList<GeoSample>? Points { get => (IReadOnlyList<GeoSample>?)GetValue(PointsProperty); set => SetValue(PointsProperty, value); }

    public RouteView()
    {
        HeightRequest = 240;
        Drawable = new RouteDrawable(this);
    }

    private sealed class RouteDrawable(RouteView owner) : IDrawable
    {
        public void Draw(ICanvas canvas, RectF rect)
        {
            var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
            var points = owner.Points ?? [];
            if (points.Count < 2)
            {
                canvas.FontColor = dark ? Color.FromArgb("#B0B0B0") : Color.FromArgb("#505050");
                canvas.FontSize = 13;
                canvas.DrawString(points.Count == 0 ? "La ruta aparecerá aquí" : "Empieza a moverte…", rect, HorizontalAlignment.Center, VerticalAlignment.Center);
                return;
            }
            RoutePainter.Paint(canvas, rect, points,
                route: dark ? Color.FromArgb("#F48FB1") : Color.FromArgb("#C2185B"),
                start: dark ? Colors.White : Color.FromArgb("#212121"),
                strokeWidth: 5, padding: 14);
        }
    }
}

/// <summary>Dibujo de la ruta compartido por la pantalla y la imagen PNG.</summary>
public static class RoutePainter
{
    public static void Paint(ICanvas canvas, RectF rect, IReadOnlyList<GeoSample> points, Color route, Color start, float strokeWidth, float padding)
    {
        var shape = RunMath.Shape(points, rect.Width, rect.Height, padding);
        canvas.StrokeColor = route;
        canvas.StrokeSize = strokeWidth;
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeLineJoin = LineJoin.Round;
        foreach (var segment in shape)
        {
            if (segment.Count < 2) continue;
            var path = new PathF();
            path.MoveTo(rect.X + segment[0].X, rect.Y + segment[0].Y);
            for (var i = 1; i < segment.Count; i++) path.LineTo(rect.X + segment[i].X, rect.Y + segment[i].Y);
            canvas.DrawPath(path);
        }

        var first = shape[0][0];
        var last = shape[^1][^1];
        canvas.StrokeColor = start;
        canvas.StrokeSize = strokeWidth * 0.8f;
        canvas.DrawCircle(rect.X + first.X, rect.Y + first.Y, strokeWidth * 1.6f);
        canvas.FillColor = route;
        canvas.FillCircle(rect.X + last.X, rect.Y + last.Y, strokeWidth * 2f);
        canvas.StrokeColor = start;
        canvas.StrokeSize = strokeWidth * 0.5f;
        canvas.DrawCircle(rect.X + last.X, rect.Y + last.Y, strokeWidth * 2f);
    }
}
