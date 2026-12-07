namespace GymTracker.Core.Entities;

/// <summary>Qué magnitud mide un tipo de medida; decide la unidad y la conversión.</summary>
public enum MeasurementKind
{
    /// <summary>Se guarda en kg (peso, masa muscular).</summary>
    Mass = 0,
    /// <summary>Se guarda en cm (circunferencias).</summary>
    Length = 1,
    /// <summary>Porcentaje 0–100 (grasa corporal).</summary>
    Percent = 2,
    /// <summary>Número libre con la unidad que escriba la usuaria; no se convierte.</summary>
    Free = 3,
}

/// <summary>Tipo de medida corporal: las del catálogo y las personalizadas (HU-C3).</summary>
public class MeasurementType : EntityBase
{
    /// <summary>Clave fija de las medidas del catálogo ("weight", "waist"…); vacía en las personalizadas.</summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public MeasurementKind Kind { get; set; }
    /// <summary>Solo para <see cref="MeasurementKind.Free"/>: la unidad que escribió la usuaria.</summary>
    public string UnitLabel { get; set; } = "";
    public bool IsCustom { get; set; }
    public int SortOrder { get; set; }
}
