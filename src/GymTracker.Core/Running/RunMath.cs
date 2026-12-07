using GymTracker.Core.Units;

namespace GymTracker.Core.Running;

/// <summary>Una lectura del GPS. La hora va en UTC.</summary>
public readonly record struct GeoSample(DateTime TimeUtc, double Lat, double Lon, double? Altitude, double Accuracy, int Segment);

/// <summary>Un kilómetro (o milla) completo: cuánto tiempo en movimiento costó.</summary>
public readonly record struct Split(int Number, double Seconds);

public sealed record RunStats(double DistanceM, double MovingSeconds, double ElevationGainM, IReadOnlyList<Split> Splits);

/// <summary>
/// Acumula una carrera punto a punto, como hacen las apps de running:
/// descarta lecturas imprecisas y saltos imposibles, ignora el temblor del GPS parado
/// y solo cuenta como tiempo en movimiento los tramos a ritmo de caminar o más (pausa automática).
/// </summary>
public sealed class RunAccumulator(double splitMeters = 1000)
{
    /// <summary>Lecturas con más error que esto (m) no se usan.</summary>
    public const double MaxAccuracyM = 30;
    /// <summary>Más rápido que esto (m/s, ~43 km/h) es un salto del GPS, no una carrera.</summary>
    public const double MaxSpeed = 12;
    /// <summary>Por debajo de esto (m/s) se considera parada: no suma tiempo en movimiento.</summary>
    public const double MinMovingSpeed = 0.5;
    /// <summary>Movimientos menores que esto (m) son temblor del GPS.</summary>
    public const double MinStepM = 2;
    /// <summary>Un hueco mayor (s) entre lecturas no cuenta como movimiento (túnel, GPS perdido).</summary>
    public const double MaxGapSeconds = 30;
    private const double ClimbThresholdM = 3;

    private GeoSample? _last;
    private double? _altRef;
    private readonly List<Split> _splits = [];
    private double _splitStartSeconds;

    public double DistanceM { get; private set; }
    public double MovingSeconds { get; private set; }
    public double ElevationGainM { get; private set; }
    public IReadOnlyList<Split> Splits => _splits;
    /// <summary>Último punto aceptado (para el ritmo actual y el dibujo en vivo).</summary>
    public GeoSample? Last => _last;

    /// <summary>Añade una lectura. Devuelve true si se aceptó como punto de la ruta.</summary>
    public bool Add(GeoSample s)
    {
        if (s.Accuracy > MaxAccuracyM) return false;
        if (_last is not { } prev || prev.Segment != s.Segment)
        {
            _last = s; // primer punto del tramo: ancla, sin distancia
            UpdateElevation(s.Altitude, reset: true);
            return true;
        }

        var dt = (s.TimeUtc - prev.TimeUtc).TotalSeconds;
        if (dt <= 0) return false;
        var d = RunMath.DistanceM(prev.Lat, prev.Lon, s.Lat, s.Lon);
        if (d / dt > MaxSpeed) return false;
        if (d < MinStepM) return false; // temblor: se sigue midiendo desde el punto anterior

        var movingDt = dt <= MaxGapSeconds && d / dt >= MinMovingSpeed ? dt : 0;
        MovingSeconds += movingDt;
        AddDistance(d, movingDt);
        UpdateElevation(s.Altitude, reset: false);
        _last = s;
        return true;
    }

    /// <param name="dt">Segundos en movimiento que costó este tramo (ya sumados a MovingSeconds).</param>
    private void AddDistance(double d, double dt)
    {
        var before = DistanceM;
        DistanceM += d;
        // Parciales: al cruzar cada km se interpola el momento exacto.
        var next = (_splits.Count + 1) * splitMeters;
        while (DistanceM >= next)
        {
            var fraction = d <= 0 ? 1 : (next - before) / d;
            var movingAtCross = MovingSeconds - dt + dt * fraction;
            _splits.Add(new Split(_splits.Count + 1, movingAtCross - _splitStartSeconds));
            _splitStartSeconds = movingAtCross;
            next = (_splits.Count + 1) * splitMeters;
        }
    }

    /// <summary>Desnivel positivo con histéresis de 3 m, para no sumar el ruido de la altitud del GPS.</summary>
    private void UpdateElevation(double? altitude, bool reset)
    {
        if (altitude is not { } alt) return;
        if (reset || _altRef is null) { _altRef = alt; return; }
        if (alt - _altRef > ClimbThresholdM) { ElevationGainM += alt - _altRef.Value; _altRef = alt; }
        else if (alt < _altRef) _altRef = alt;
    }

    public RunStats Stats() => new(DistanceM, MovingSeconds, ElevationGainM, _splits.ToList());
}

public static class RunMath
{
    private const double EarthRadiusM = 6_371_000;

    /// <summary>Distancia sobre la Tierra (fórmula del haversine), en metros.</summary>
    public static double DistanceM(double lat1, double lon1, double lat2, double lon2)
    {
        static double Rad(double deg) => deg * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLon = Rad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * EarthRadiusM * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    /// <summary>Recalcula una carrera entera desde sus puntos (al terminar o al recuperarla).</summary>
    public static RunStats Compute(IEnumerable<GeoSample> samples, DistanceUnit unit = DistanceUnit.Km)
    {
        var acc = new RunAccumulator(SplitMeters(unit));
        foreach (var s in samples) acc.Add(s);
        return acc.Stats();
    }

    public static double SplitMeters(DistanceUnit unit) => unit == DistanceUnit.Mi ? UnitConverter.MetersPerMile : 1000;

    /// <summary>Segundos por km (o milla). Null si aún no hay distancia suficiente.</summary>
    public static double? Pace(double seconds, double meters, DistanceUnit unit = DistanceUnit.Km) =>
        meters < 10 || seconds <= 0 ? null : seconds / (meters / SplitMeters(unit));

    /// <summary>"5:32" (minutos:segundos). "—" si no hay ritmo.</summary>
    public static string FormatPace(double? secondsPerUnit)
    {
        if (secondsPerUnit is not { } p || !double.IsFinite(p) || p > 3600) return "—";
        var total = (int)Math.Round(p);
        return $"{total / 60}:{total % 60:00}";
    }

    /// <summary>"1:02:03" o "12:03".</summary>
    public static string FormatDuration(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, Math.Round(seconds)));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }

    /// <summary>Pasos por minuto en movimiento.</summary>
    public static double? Cadence(long steps, double movingSeconds) =>
        steps <= 0 || movingSeconds < 30 ? null : steps / (movingSeconds / 60);

    /// <summary>
    /// Ritmo actual: el de los últimos <paramref name="windowSeconds"/> segundos de puntos aceptados.
    /// </summary>
    public static double? CurrentPace(IReadOnlyList<GeoSample> recent, DistanceUnit unit, double windowSeconds = 30)
    {
        if (recent.Count < 2) return null;
        var end = recent[^1];
        double meters = 0, seconds = 0;
        for (var i = recent.Count - 1; i > 0; i--)
        {
            var a = recent[i - 1];
            var b = recent[i];
            if (a.Segment != b.Segment || (end.TimeUtc - a.TimeUtc).TotalSeconds > windowSeconds) break;
            meters += DistanceM(a.Lat, a.Lon, b.Lat, b.Lon);
            seconds += (b.TimeUtc - a.TimeUtc).TotalSeconds;
        }
        return seconds < 5 || meters / seconds < RunAccumulator.MinMovingSpeed ? null : Pace(seconds, meters, unit);
    }

    /// <summary>
    /// Forma de la ruta en un rectángulo de <paramref name="width"/>×<paramref name="height"/>,
    /// sin deformarla (proyección equirectangular corregida por la latitud), centrada.
    /// Devuelve un trazo por segmento (las pausas no se unen).
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<(float X, float Y)>> Shape(IReadOnlyList<GeoSample> samples, float width, float height, float padding)
    {
        if (samples.Count == 0) return [];
        var lat0 = samples.Average(s => s.Lat) * Math.PI / 180;
        var k = Math.Cos(lat0);
        double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
        foreach (var s in samples)
        {
            var x = s.Lon * k;
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, s.Lat); maxY = Math.Max(maxY, s.Lat);
        }
        var spanX = Math.Max(maxX - minX, 1e-6);
        var spanY = Math.Max(maxY - minY, 1e-6);
        var w = width - 2 * padding;
        var h = height - 2 * padding;
        var scale = Math.Min(w / spanX, h / spanY);
        var offX = padding + (w - spanX * scale) / 2;
        var offY = padding + (h - spanY * scale) / 2;

        return samples
            .GroupBy(s => s.Segment)
            .OrderBy(g => g.Key)
            .Select(g => (IReadOnlyList<(float, float)>)g
                .Select(s => ((float)(offX + (s.Lon * k - minX) * scale), (float)(offY + (maxY - s.Lat) * scale)))
                .ToList())
            .ToList();
    }
}
