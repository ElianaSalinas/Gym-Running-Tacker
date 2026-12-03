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
    public UnitSystem UnitSystem { get; set; } = UnitSystem.Metric;
    public ThemePreference Theme { get; set; } = ThemePreference.Dark;
}
