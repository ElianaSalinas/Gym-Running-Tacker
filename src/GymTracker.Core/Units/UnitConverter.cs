namespace GymTracker.Core.Units;

/// <summary>Unidad para el peso corporal y las cargas.</summary>
public enum MassUnit { Kg = 0, Lb = 1 }

/// <summary>Unidad para mostrar la altura.</summary>
public enum HeightUnit { Cm = 0, FeetInches = 1 }

/// <summary>Unidad para las medidas corporales (circunferencias).</summary>
public enum LengthUnit { Cm = 0, In = 1 }

/// <summary>Unidad para distancias (pasos, carreras).</summary>
public enum DistanceUnit { Km = 0, Mi = 1 }

/// <summary>Unidad para el agua y otros líquidos.</summary>
public enum VolumeUnit { Ml = 0, FlOz = 1 }

/// <summary>
/// Conversión de unidades. La base de datos guarda siempre SI (kg, cm, ml);
/// la conversión solo ocurre en la vista (RF-11, HU-C1).
/// Cada magnitud tiene su propia unidad: se puede usar kg para el peso y pies para la altura.
/// </summary>
public static class UnitConverter
{
    public const double KgPerLb = 0.45359237;
    public const double CmPerInch = 2.54;
    public const int InchesPerFoot = 12;
    public const double MetersPerMile = 1609.344;
    public const double MlPerFlOz = 29.5735295625;

    public static double LbToKg(double lb) => lb * KgPerLb;
    public static double KgToLb(double kg) => kg / KgPerLb;
    public static double InchToCm(double inch) => inch * CmPerInch;
    public static double CmToInch(double cm) => cm / CmPerInch;
    public static double FlOzToMl(double flOz) => flOz * MlPerFlOz;
    public static double MlToFlOz(double ml) => ml / MlPerFlOz;

    public static double MassToSi(double value, MassUnit unit) => unit == MassUnit.Lb ? LbToKg(value) : value;
    public static double MassFromSi(double kg, MassUnit unit) => unit == MassUnit.Lb ? KgToLb(kg) : kg;

    public static double LengthToSi(double value, LengthUnit unit) => unit == LengthUnit.In ? InchToCm(value) : value;
    public static double LengthFromSi(double cm, LengthUnit unit) => unit == LengthUnit.In ? CmToInch(cm) : cm;

    /// <summary>cm → pies y pulgadas (pulgadas redondeadas a 0,1; 11,96 pasa al pie siguiente).</summary>
    public static (int Feet, double Inches) CmToFeetInches(double cm)
    {
        var totalInches = Math.Round(CmToInch(cm), 1);
        var feet = (int)Math.Floor(totalInches / InchesPerFoot);
        var inches = Math.Round(totalInches - feet * InchesPerFoot, 1);
        return (feet, inches);
    }

    public static double FeetInchesToCm(int feet, double inches) => InchToCm(feet * InchesPerFoot + inches);

    public static double VolumeToSi(double value, VolumeUnit unit) => unit == VolumeUnit.FlOz ? FlOzToMl(value) : value;
    public static double VolumeFromSi(double ml, VolumeUnit unit) => unit == VolumeUnit.FlOz ? MlToFlOz(ml) : ml;
    public static double DistanceFromMeters(double m, DistanceUnit unit) => unit == DistanceUnit.Mi ? m / MetersPerMile : m / 1000;
    public static double DistanceToMeters(double value, DistanceUnit unit) => unit == DistanceUnit.Mi ? value * MetersPerMile : value * 1000;
    public static string Label(DistanceUnit unit) => unit == DistanceUnit.Mi ? "mi" : "km";

    public static string Label(VolumeUnit unit) => unit == VolumeUnit.FlOz ? "fl oz" : "ml";

    public static string Label(MassUnit unit) => unit == MassUnit.Lb ? "lb" : "kg";
    public static string Label(LengthUnit unit) => unit == LengthUnit.In ? "in" : "cm";

    public static string FormatHeight(double cm, HeightUnit unit)
    {
        if (unit == HeightUnit.Cm) return $"{Math.Round(cm):0} cm";
        var (feet, inches) = CmToFeetInches(cm);
        return $"{feet}′ {inches:0.#}″";
    }
}
