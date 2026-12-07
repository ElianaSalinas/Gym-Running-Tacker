using GymTracker.App.Services;
using GymTracker.Core.Progress;

namespace GymTracker.App.Controls;

/// <summary>
/// Gráfico sin dependencias (RF-10, sección 9): barras para totales diarios o línea para evolución,
/// línea de tendencia opcional (media móvil, HU-C2), objetivo punteado y valor al tocar un punto.
/// </summary>
public sealed class PeriodChart : GraphicsView
{
    public static readonly BindableProperty PointsProperty = Create(nameof(Points), typeof(IReadOnlyList<ChartPoint>));
    public static readonly BindableProperty TrendProperty = Create(nameof(Trend), typeof(IReadOnlyList<ChartPoint>));
    public static readonly BindableProperty BarsProperty = Create(nameof(Bars), typeof(bool), false);
    public static readonly BindableProperty GoalProperty = Create(nameof(Goal), typeof(double?));
    public static readonly BindableProperty UnitProperty = Create(nameof(Unit), typeof(string), "");
    public static readonly BindableProperty DecimalsProperty = Create(nameof(Decimals), typeof(int), 1);
    public static readonly BindableProperty FromProperty = Create(nameof(From), typeof(DateOnly?));
    public static readonly BindableProperty ToProperty = Create(nameof(To), typeof(DateOnly?));
    public static readonly BindableProperty EmptyTextProperty = Create(nameof(EmptyText), typeof(string), "Sin datos en este periodo");

    private static BindableProperty Create(string name, Type type, object? defaultValue = null) =>
        BindableProperty.Create(name, type, typeof(PeriodChart), defaultValue, propertyChanged: (b, _, _) =>
        {
            var chart = (PeriodChart)b;
            chart._selected = -1;
            chart.Invalidate();
        });

    public IReadOnlyList<ChartPoint>? Points { get => (IReadOnlyList<ChartPoint>?)GetValue(PointsProperty); set => SetValue(PointsProperty, value); }
    /// <summary>Línea de tendencia sobre los puntos (por ejemplo, la media de 7 días del peso).</summary>
    public IReadOnlyList<ChartPoint>? Trend { get => (IReadOnlyList<ChartPoint>?)GetValue(TrendProperty); set => SetValue(TrendProperty, value); }
    public bool Bars { get => (bool)GetValue(BarsProperty); set => SetValue(BarsProperty, value); }
    public double? Goal { get => (double?)GetValue(GoalProperty); set => SetValue(GoalProperty, value); }
    public string Unit { get => (string)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public int Decimals { get => (int)GetValue(DecimalsProperty); set => SetValue(DecimalsProperty, value); }
    /// <summary>Primer día del eje X. Si falta, el del primer punto.</summary>
    public DateOnly? From { get => (DateOnly?)GetValue(FromProperty); set => SetValue(FromProperty, value); }
    /// <summary>Último día del eje X. Si falta, el del último punto.</summary>
    public DateOnly? To { get => (DateOnly?)GetValue(ToProperty); set => SetValue(ToProperty, value); }
    public string EmptyText { get => (string)GetValue(EmptyTextProperty); set => SetValue(EmptyTextProperty, value); }

    private int _selected = -1;
    private Func<float, int>? _hit;

    public PeriodChart()
    {
        HeightRequest = 200;
        Drawable = new ChartDrawable(this);
        StartInteraction += (_, e) => Select(e.Touches);
        DragInteraction += (_, e) => Select(e.Touches);
    }

    private void Select(PointF[] touches)
    {
        if (touches.Length == 0 || _hit is null) return;
        var index = _hit(touches[0].X);
        if (index == _selected) return;
        _selected = index;
        Invalidate();
    }

    private string Describe(ChartPoint p)
    {
        var when = p.Start == p.End
            ? p.Start.ToString("ddd d MMM")
            : $"{p.Start:d MMM} – {p.End:d MMM}";
        var text = $"{when}: {NumberText.Format(p.Value, Decimals)} {Unit}".TrimEnd();
        if (Trend?.FirstOrDefault(t => t.Start == p.Start) is { Start.Year: > 1 } trend)
            text += $" · media {NumberText.Format(trend.Value, Decimals)}";
        return text;
    }

    private sealed class ChartDrawable(PeriodChart owner) : IDrawable
    {
        public void Draw(ICanvas canvas, RectF rect)
        {
            var points = owner.Points ?? [];
            var trend = owner.Trend ?? [];
            var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
            var text = dark ? Color.FromArgb("#B0B0B0") : Color.FromArgb("#505050");
            var grid = dark ? Color.FromArgb("#3A3A3A") : Color.FromArgb("#E0E0E0");
            var accent = dark ? Color.FromArgb("#F48FB1") : Color.FromArgb("#C2185B");
            var goalColor = dark ? Color.FromArgb("#F5B971") : Color.FromArgb("#B45309");
            var strong = dark ? Colors.White : Colors.Black;

            canvas.FontColor = text;
            canvas.FontSize = 12;
            owner._hit = null;

            if (points.Count == 0)
            {
                canvas.DrawString(owner.EmptyText, rect, HorizontalAlignment.Center, VerticalAlignment.Center);
                return;
            }

            // Eje X: de From a To (días), cada punto ocupa su tramo de días.
            var first = owner.From ?? points[0].Start;
            var last = owner.To ?? points[^1].End;
            var span = Math.Max(1, last.DayNumber - first.DayNumber + 1);

            // Eje Y: las barras empiezan en 0; las líneas se ajustan a los datos.
            var values = points.Select(p => p.Value).Concat(trend.Select(t => t.Value)).ToList();
            if (owner.Goal is { } g) values.Add(g);
            double min = values.Min(), max = values.Max();
            if (owner.Bars) { min = 0; max = Math.Max(max * 1.1, 1); }
            else
            {
                if (max - min < 1) { min -= 0.5; max += 0.5; }
                var pad = (max - min) * 0.1;
                min -= pad; max += pad;
            }

            const float left = 48, bottom = 22, top = 24, right = 8;
            var plot = new RectF(rect.X + left, rect.Y + top, rect.Width - left - right, rect.Height - top - bottom);
            var dayWidth = plot.Width / span;

            float Center(ChartPoint p) => plot.X + dayWidth * ((p.Start.DayNumber + p.End.DayNumber) / 2f - first.DayNumber + 0.5f);
            float Y(double v) => plot.Bottom - (float)((v - min) / (max - min)) * plot.Height;

            // Rejilla y etiquetas del eje Y.
            canvas.StrokeColor = grid;
            canvas.StrokeSize = 1;
            for (var i = 0; i <= 2; i++)
            {
                var v = owner.Bars ? max / 1.1 * i / 2 : min + (max - min) * (0.1 + 0.4 * i);
                var y = Y(v);
                canvas.DrawLine(plot.X, y, plot.Right, y);
                canvas.DrawString(Short(v), rect.X, y - 8, left - 6, 16, HorizontalAlignment.Right, VerticalAlignment.Center);
            }

            // Fechas de inicio y fin.
            canvas.DrawString(first.ToString("d MMM"), plot.X, plot.Bottom + 4, 90, 16, HorizontalAlignment.Left, VerticalAlignment.Top);
            canvas.DrawString(last.ToString("d MMM"), plot.Right - 90, plot.Bottom + 4, 90, 16, HorizontalAlignment.Right, VerticalAlignment.Top);

            // Datos.
            if (owner.Bars)
            {
                canvas.FillColor = accent;
                foreach (var p in points)
                {
                    var w = Math.Max(2, dayWidth * (p.End.DayNumber - p.Start.DayNumber + 1) * 0.7f);
                    var y = Y(p.Value);
                    canvas.FillRoundedRectangle(Center(p) - w / 2, y, w, plot.Bottom - y, Math.Min(3, w / 2));
                }
            }
            else
            {
                var hasTrend = trend.Count > 0;
                canvas.StrokeColor = hasTrend ? text : accent;
                canvas.StrokeSize = hasTrend ? 1 : 2;
                for (var i = 1; i < points.Count; i++)
                    canvas.DrawLine(Center(points[i - 1]), Y(points[i - 1].Value), Center(points[i]), Y(points[i].Value));
                canvas.FillColor = hasTrend ? text : accent;
                foreach (var p in points)
                    canvas.FillCircle(Center(p), Y(p.Value), 3);

                canvas.StrokeColor = accent;
                canvas.StrokeSize = 3;
                canvas.StrokeLineCap = LineCap.Round;
                for (var i = 1; i < trend.Count; i++)
                    canvas.DrawLine(Center(trend[i - 1]), Y(trend[i - 1].Value), Center(trend[i]), Y(trend[i].Value));
            }

            // Objetivo: línea punteada con su etiqueta.
            if (owner.Goal is { } goal)
            {
                var y = Y(goal);
                canvas.StrokeColor = goalColor;
                canvas.StrokeSize = 1.5f;
                canvas.StrokeDashPattern = [6, 4];
                canvas.DrawLine(plot.X, y, plot.Right, y);
                canvas.StrokeDashPattern = null;
                canvas.FontColor = goalColor;
                canvas.DrawString("objetivo", plot.Right - 80, y - 16, 80, 14, HorizontalAlignment.Right, VerticalAlignment.Bottom);
                canvas.FontColor = text;
            }

            // Tocar: el punto más cercano en X.
            var centers = points.Select(Center).ToArray();
            owner._hit = x =>
            {
                var best = 0;
                for (var i = 1; i < centers.Length; i++)
                    if (Math.Abs(centers[i] - x) < Math.Abs(centers[best] - x)) best = i;
                return best;
            };

            var selected = owner._selected;
            canvas.FontSize = 13;
            if (selected >= 0 && selected < points.Count)
            {
                var p = points[selected];
                var x = centers[selected];
                canvas.StrokeColor = strong;
                canvas.StrokeSize = 1;
                canvas.DrawLine(x, plot.Y, x, plot.Bottom);
                canvas.FillColor = strong;
                canvas.FillCircle(x, Y(p.Value), 4);
                canvas.FontColor = strong;
                canvas.DrawString(owner.Describe(p), rect.X, rect.Y, rect.Width, top - 4, HorizontalAlignment.Center, VerticalAlignment.Center);
            }
            else
            {
                canvas.DrawString("Toca el gráfico para ver un valor", rect.X, rect.Y, rect.Width, top - 4, HorizontalAlignment.Center, VerticalAlignment.Center);
            }
        }

        /// <summary>Etiqueta corta del eje Y: 12.500 → "12,5k".</summary>
        private static string Short(double v) =>
            Math.Abs(v) >= 10000 ? NumberText.Format(v / 1000, 1) + "k" : NumberText.Format(v, Math.Abs(v) >= 100 ? 0 : 1);
    }
}
