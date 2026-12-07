using GymTracker.App.Controls;
using GymTracker.Core.Entities;
using GymTracker.Core.Running;
using GymTracker.Core.Units;
using Microsoft.Maui.Graphics.Platform;
using Font = Microsoft.Maui.Graphics.Font;

namespace GymTracker.App.Features.Running;

/// <summary>
/// Imagen PNG para compartir (estilo de las apps de running): forma de la ruta en rosa sobre fondo oscuro
/// (o el perfil de tramos, en caminadora) y debajo distancia, tiempo, ritmo, desnivel, pasos y cadencia.
/// 1080×1350 (formato vertical de redes).
/// </summary>
public static class RunImage
{
    public const int Width = 1080;
    public const int Height = 1350;

    private static readonly Color Pink = Color.FromArgb("#F48FB1");
    private static readonly Color Muted = Color.FromArgb("#B0B0B0");

    /// <param name="tramos">En caminadora, los tramos: se dibuja el perfil de velocidades en vez de la ruta.</param>
    public static byte[] Render(RunSession run, IReadOnlyList<GeoSample> points, DistanceUnit unit, IReadOnlyList<TreadmillTramo>? tramos = null)
    {
        using var context = new PlatformBitmapExportService().CreateContext(Width, Height, 1);
        var canvas = context.Canvas;

        // Fondo: negro con un toque rosa arriba.
        var background = new LinearGradientPaint
        {
            StartColor = Color.FromArgb("#3D1A2A"),
            EndColor = Color.FromArgb("#121212"),
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 0.6),
        };
        var full = new RectF(0, 0, Width, Height);
        canvas.SetFillPaint(background, full);
        canvas.FillRectangle(full);

        // Cabecera.
        canvas.Font = Font.DefaultBold;
        canvas.FontColor = Colors.White;
        canvas.FontSize = 46;
        canvas.DrawString(run.Name, 80, 60, Width - 160, 60, HorizontalAlignment.Left, VerticalAlignment.Center);
        canvas.Font = Font.Default;
        canvas.FontColor = Muted;
        canvas.FontSize = 32;
        canvas.DrawString(RunText.When(run.StartedAt), 80, 120, Width - 160, 44, HorizontalAlignment.Left, VerticalAlignment.Center);

        // Ruta.
        var routeBox = new RectF(80, 190, Width - 160, 640);
        var treadmill = run.Kind == RunKind.Treadmill;
        if (treadmill && tramos is { Count: > 0 })
            IntervalPainter.Paint(canvas, routeBox, tramos, unit, Pink, Colors.White, Muted, fontSize: 34, padding: 20);
        else if (points.Count >= 2)
            RoutePainter.Paint(canvas, routeBox, points, Pink, Colors.White, strokeWidth: 12, padding: 30);

        // Cifras: fila principal grande y fila secundaria.
        var main = new (string Label, string Value)[]
        {
            ("Distancia", RunText.Distance(run.DistanceM, unit)),
            ("Tiempo", RunMath.FormatDuration(run.MovingSeconds)),
            ("Ritmo", RunText.AveragePace(run.MovingSeconds, run.DistanceM, unit)),
        };
        DrawRow(canvas, main, y: 880, valueSize: 60);

        var extra = new List<(string, string)>();
        if (treadmill)
        {
            extra.Add(("Vel. media", TreadmillMath.FormatSpeed(TreadmillMath.Speed(run.MovingSeconds, run.DistanceM, unit), unit)));
            extra.Add(("Tramos", (tramos?.Count ?? 0).ToString()));
            extra.Add(("Lugar", "Caminadora"));
        }
        else
        {
            extra.Add(("Desnivel", $"+{run.ElevationGainM:0} m"));
            if (run.Steps > 0)
            {
                extra.Add(("Pasos", RunText.Steps(run.Steps)));
                extra.Add(("Cadencia", RunText.Cadence(run.Steps, run.MovingSeconds)));
            }
            else extra.Add(("Tiempo total", RunMath.FormatDuration(run.ElapsedSeconds)));
        }
        DrawRow(canvas, extra, y: 1060, valueSize: 44);

        // Pie.
        canvas.Font = Font.DefaultBold;
        canvas.FontColor = Pink;
        canvas.FontSize = 30;
        canvas.DrawString("Gym Running Tracker", 0, Height - 90, Width, 50, HorizontalAlignment.Center, VerticalAlignment.Center);

        using var stream = new MemoryStream();
        context.Image.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private static void DrawRow(ICanvas canvas, IReadOnlyList<(string Label, string Value)> items, float y, float valueSize)
    {
        var column = (Width - 160f) / items.Count;
        for (var i = 0; i < items.Count; i++)
        {
            var x = 80 + column * i;
            canvas.Font = Font.Default;
            canvas.FontColor = Muted;
            canvas.FontSize = 30;
            canvas.DrawString(items[i].Label, x, y, column, 40, HorizontalAlignment.Center, VerticalAlignment.Center);
            canvas.Font = Font.DefaultBold;
            canvas.FontColor = Colors.White;
            canvas.FontSize = valueSize;
            canvas.DrawString(items[i].Value, x, y + 44, column, valueSize + 20, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }
}
