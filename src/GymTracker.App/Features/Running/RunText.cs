using System.Globalization;
using GymTracker.Core.Running;
using GymTracker.Core.Units;

namespace GymTracker.App.Features.Running;

/// <summary>Textos de las carreras en la unidad de la usuaria (km o millas).</summary>
public static class RunText
{
    public static string Number(double meters, DistanceUnit unit) =>
        UnitConverter.DistanceFromMeters(meters, unit).ToString("0.00", CultureInfo.CurrentCulture);

    public static string Distance(double meters, DistanceUnit unit) => $"{Number(meters, unit)} {UnitConverter.Label(unit)}";

    /// <summary>Ritmo a partir de segundos por km: "5:32 /km" o "8:55 /mi".</summary>
    public static string Pace(double? secondsPerKm, DistanceUnit unit) =>
        secondsPerKm is not { } p ? "—" : $"{RunMath.FormatPace(unit == DistanceUnit.Mi ? p * UnitConverter.MetersPerMile / 1000 : p)} /{UnitConverter.Label(unit)}";

    public static string AveragePace(double movingSeconds, double meters, DistanceUnit unit) =>
        Pace(RunMath.Pace(movingSeconds, meters), unit);

    public static string Steps(long steps) => steps.ToString("N0", CultureInfo.CurrentCulture);

    public static string Cadence(long steps, double movingSeconds) =>
        RunMath.Cadence(steps, movingSeconds) is { } c ? $"{c:0} ppm" : "—";

    public static string When(DateTime startedUtc) =>
        startedUtc.ToLocalTime().ToString("ddd d MMM yyyy, HH:mm", CultureInfo.CurrentCulture);
}
