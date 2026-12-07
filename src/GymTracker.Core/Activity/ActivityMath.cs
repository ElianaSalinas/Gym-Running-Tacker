using GymTracker.Core.Entities;

namespace GymTracker.Core.Activity;

/// <summary>Totales diarios leídos de Health Connect.</summary>
public sealed record ActivitySample(DateTime Day, long Steps, double DistanceM, double ActiveKcal, double ActiveMin);

public enum HealthStatus
{
    /// <summary>El teléfono no puede usar Health Connect.</summary>
    Unavailable,
    /// <summary>Falta instalar o actualizar Health Connect (Android 9–13).</summary>
    NeedsInstall,
    /// <summary>Disponible, pero sin permiso de lectura de pasos.</summary>
    NoPermission,
    Ready,
}

public static class ActivityMath
{
    public static DateTime DayKey(DateTime day) => DateTime.SpecifyKind(day.Date, DateTimeKind.Unspecified);

    /// <summary>Longitud de paso aproximada: 41,4 % de la altura (sin altura, 0,7 m).</summary>
    public static double StrideMeters(double? heightCm) => heightCm is > 0 ? heightCm.Value * 0.00414 : 0.7;

    /// <summary>Distancia estimada a partir de los pasos, para registros manuales sin distancia.</summary>
    public static double EstimateDistanceM(long steps, double? heightCm) => steps * StrideMeters(heightCm);

    /// <summary>Validación de un registro manual. Devuelve el error o null.</summary>
    public static string? Validate(DailyActivity a) =>
        a.Steps is < 0 or > 200_000 ? "Los pasos van de 0 a 200.000."
        : a.DistanceM is < 0 or > 300_000 ? "La distancia va de 0 a 300 km."
        : a.ActiveKcal is < 0 or > 10_000 ? "Las kcal activas van de 0 a 10.000."
        : a.ActiveMin is < 0 or > 1440 ? "Los minutos activos van de 0 a 1.440."
        : null;

    /// <summary>Días seguidos (hasta ayer u hoy) que alcanzaron el objetivo.</summary>
    public static int Streak(IEnumerable<DailyActivity> days, int goal, DateTime today)
    {
        var byDay = days.ToDictionary(d => d.Day.Date, d => d.Steps);
        var day = today.Date;
        if (!(byDay.TryGetValue(day, out var t) && t >= goal)) day = day.AddDays(-1); // hoy aún puede completarse
        var streak = 0;
        while (byDay.TryGetValue(day, out var s) && s >= goal) { streak++; day = day.AddDays(-1); }
        return streak;
    }
}
