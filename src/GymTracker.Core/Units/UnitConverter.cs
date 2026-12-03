namespace GymTracker.Core.Units;

public enum UnitSystem { Metric = 0, Imperial = 1 }

/// <summary>
/// Conversión de unidades. La base de datos guarda siempre SI (kg, cm, ml);
/// la conversión solo ocurre en la vista (RF-11, HU-C1).
/// </summary>
public static class UnitConverter
{
    public const double KgPerLb = 0.45359237;
    public const double CmPerInch = 2.54;
    public const double MlPerFlOz = 29.5735295625;

    public static double LbToKg(double lb) => lb * KgPerLb;
    public static double KgToLb(double kg) => kg / KgPerLb;
    public static double InchToCm(double inch) => inch * CmPerInch;
    public static double CmToInch(double cm) => cm / CmPerInch;
    public static double FlOzToMl(double flOz) => flOz * MlPerFlOz;
    public static double MlToFlOz(double ml) => ml / MlPerFlOz;

    /// <summary>Masa introducida en la unidad de la usuaria → kg.</summary>
    public static double MassToSi(double value, UnitSystem system) =>
        system == UnitSystem.Imperial ? LbToKg(value) : value;

    /// <summary>kg → unidad de la usuaria.</summary>
    public static double MassFromSi(double kg, UnitSystem system) =>
        system == UnitSystem.Imperial ? KgToLb(kg) : kg;

    public static double LengthToSi(double value, UnitSystem system) =>
        system == UnitSystem.Imperial ? InchToCm(value) : value;

    public static double LengthFromSi(double cm, UnitSystem system) =>
        system == UnitSystem.Imperial ? CmToInch(cm) : cm;

    public static string MassUnit(UnitSystem system) => system == UnitSystem.Imperial ? "lb" : "kg";
    public static string LengthUnit(UnitSystem system) => system == UnitSystem.Imperial ? "in" : "cm";
}
