using System.Globalization;

namespace GymTracker.App.Services;

/// <summary>Lectura y escritura de números aceptando coma o punto decimal.</summary>
public static class NumberText
{
    public static bool TryParse(string? text, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        return double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value);
    }

    public static string Format(double value, int decimals = 1) =>
        Math.Round(value, decimals).ToString(decimals == 0 ? "0" : "0." + new string('#', decimals), CultureInfo.CurrentCulture);

    public static string Signed(double value, int decimals = 1) =>
        (value > 0 ? "+" : value < 0 ? "−" : "") + Format(Math.Abs(value), decimals);
}
