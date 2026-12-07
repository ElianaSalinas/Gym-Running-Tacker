using GymTracker.Core.Units;

namespace GymTracker.Core.Entities;

public enum Sex { NotSpecified = 0, Female = 1, Male = 2 }

public enum ThemePreference { System = 0, Light = 1, Dark = 2 }

/// <summary>Perfil de la usuaria. Una fila en el MVP; varias en multiusuario (Etapa 3).</summary>
public class UserProfile : EntityBase
{
    public string Name { get; set; } = "";
    public DateTime? BirthDate { get; set; }
    public Sex Sex { get; set; }
    /// <summary>Altura siempre en centímetros (SI); la vista convierte.</summary>
    public double? HeightCm { get; set; }
    public MassUnit WeightUnit { get; set; } = MassUnit.Kg;
    public HeightUnit HeightUnit { get; set; } = HeightUnit.Cm;
    public LengthUnit MeasureUnit { get; set; } = LengthUnit.Cm;
    public VolumeUnit WaterUnit { get; set; } = VolumeUnit.Ml;
    /// <summary>Botones de agua rápidos en ml, separados por comas (HU-D4).</summary>
    public string WaterQuickMl { get; set; } = "250,500,750";
    public DistanceUnit DistanceUnit { get; set; } = DistanceUnit.Km;
    /// <summary>Objetivo diario de pasos.</summary>
    public int StepGoal { get; set; } = 8000;
    public ThemePreference Theme { get; set; } = ThemePreference.Dark;
}
