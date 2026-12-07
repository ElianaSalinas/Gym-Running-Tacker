using System.Globalization;
using GymTracker.Core.Units;

namespace GymTracker.Core.Running;

/// <summary>Cómo se escribe cada tramo: velocidad de la máquina, ritmo, o la distancia que marcó.</summary>
public enum IntervalInput { Speed = 0, Pace = 1, Distance = 2 }

/// <summary>Un tramo ya calculado: duración y distancia (en metros).</summary>
public readonly record struct TreadmillTramo(double Seconds, double DistanceM);

/// <summary>Carreras en caminadora escritas a mano, por tramos (C# puro).</summary>
public static class TreadmillMath
{
    /// <summary>
    /// Duración escrita por la usuaria: "25" = 25 min, "5:30" = 5 min 30 s, "1:05:00" = 1 h 5 min,
    /// "2,5" o "2.5" = 2 min 30 s. Null si no se entiende o es 0.
    /// </summary>
    public static double? ParseDuration(string? text)
    {
        var t = (text ?? "").Trim();
        if (t.Length == 0) return null;
        if (t.Contains(':'))
        {
            var parts = t.Split(':');
            if (parts.Length > 3 || parts.Any(p => !int.TryParse(p.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out _))) return null;
            var values = parts.Select(p => int.Parse(p.Trim(), CultureInfo.InvariantCulture)).ToArray();
            if (values.Skip(1).Any(v => v >= 60)) return null;
            double seconds = values.Length == 3 ? values[0] * 3600 + values[1] * 60 + values[2] : values[0] * 60 + values[1];
            return seconds > 0 ? seconds : null;
        }
        return ParseNumber(t) is { } minutes && minutes > 0 ? minutes * 60 : null;
    }

    /// <summary>Ritmo "5:30" (min:s por km o milla) o "5,5" minutos. Devuelve segundos por unidad.</summary>
    public static double? ParsePace(string? text)
    {
        var t = (text ?? "").Trim();
        if (t.Contains(':') && t.Split(':').Length != 2) return null;
        return ParseDuration(t);
    }

    /// <summary>Número con coma o punto decimal. Null si no es un número positivo o cero.</summary>
    public static double? ParseNumber(string? text)
    {
        var t = (text ?? "").Trim().Replace(',', '.');
        return double.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) && v >= 0 ? v : null;
    }

    /// <summary>
    /// Distancia de un tramo según lo escrito: velocidad en km/h o mph, ritmo en min por km o milla,
    /// o la distancia directamente en km o millas. Null si falta algo o no tiene sentido.
    /// </summary>
    public static double? DistanceM(IntervalInput input, double seconds, string? value, DistanceUnit unit)
    {
        if (seconds <= 0) return null;
        var unitMeters = UnitConverter.DistanceToMeters(1, unit);
        switch (input)
        {
            case IntervalInput.Speed:
                return ParseNumber(value) is { } speed && speed > 0 && speed <= 40 ? speed * unitMeters * seconds / 3600 : null;
            case IntervalInput.Pace:
                return ParsePace(value) is { } pace && pace >= 60 ? seconds / pace * unitMeters : null;
            default:
                return ParseNumber(value) is { } distance && distance > 0 && distance <= 200 ? distance * unitMeters : null;
        }
    }

    public static double TotalSeconds(IEnumerable<TreadmillTramo> tramos) => tramos.Sum(t => t.Seconds);

    public static double TotalMeters(IEnumerable<TreadmillTramo> tramos) => tramos.Sum(t => t.DistanceM);

    /// <summary>Velocidad en km/h o mph.</summary>
    public static double? Speed(double seconds, double meters, DistanceUnit unit) =>
        seconds > 0 && meters > 0 ? UnitConverter.DistanceFromMeters(meters, unit) / (seconds / 3600) : null;

    /// <summary>"10,5 km/h" o "6,5 mph".</summary>
    public static string FormatSpeed(double? speed, DistanceUnit unit) =>
        speed is not { } s ? "—" : $"{s.ToString("0.0", CultureInfo.CurrentCulture)} {(unit == DistanceUnit.Mi ? "mph" : "km/h")}";

    /// <summary>Lo que se muestra en la casilla al volver a abrir un tramo guardado.</summary>
    public static string ValueText(IntervalInput input, double seconds, double meters, DistanceUnit unit) => input switch
    {
        IntervalInput.Speed => Speed(seconds, meters, unit)?.ToString("0.#", CultureInfo.CurrentCulture) ?? "",
        IntervalInput.Pace => RunMath.FormatPace(RunMath.Pace(seconds, meters, unit)),
        _ => UnitConverter.DistanceFromMeters(meters, unit).ToString("0.##", CultureInfo.CurrentCulture),
    };

    /// <summary>"25:00" o "1:05:00" para la casilla de duración.</summary>
    public static string DurationText(double seconds)
    {
        var s = (int)Math.Round(seconds);
        return s >= 3600 ? $"{s / 3600}:{s % 3600 / 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }
}
