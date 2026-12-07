using GymTracker.Core.Entities;
using GymTracker.Core.Units;

namespace GymTracker.Core.Body;

/// <summary>Convierte el valor de una medida entre SI y la unidad que eligió la usuaria.</summary>
public static class MetricUnits
{
    public static string Label(MeasurementType type, UserProfile profile) => type.Kind switch
    {
        MeasurementKind.Mass => UnitConverter.Label(profile.WeightUnit),
        MeasurementKind.Length => UnitConverter.Label(profile.MeasureUnit),
        MeasurementKind.Percent => "%",
        _ => type.UnitLabel,
    };

    public static double ToSi(MeasurementType type, double value, UserProfile profile) => type.Kind switch
    {
        MeasurementKind.Mass => UnitConverter.MassToSi(value, profile.WeightUnit),
        MeasurementKind.Length => UnitConverter.LengthToSi(value, profile.MeasureUnit),
        _ => value,
    };

    public static double FromSi(MeasurementType type, double valueSi, UserProfile profile) => type.Kind switch
    {
        MeasurementKind.Mass => UnitConverter.MassFromSi(valueSi, profile.WeightUnit),
        MeasurementKind.Length => UnitConverter.LengthFromSi(valueSi, profile.MeasureUnit),
        _ => valueSi,
    };

    /// <summary>Rango aceptado en SI, para frenar errores de tecleo (p. ej. 700 kg).</summary>
    public static (double Min, double Max) ValidRangeSi(MeasurementKind kind) => kind switch
    {
        MeasurementKind.Mass => (1, 500),
        MeasurementKind.Length => (1, 300),
        MeasurementKind.Percent => (0, 100),
        _ => (double.MinValue, double.MaxValue),
    };
}
