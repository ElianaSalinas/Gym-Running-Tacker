namespace GymTracker.Core.Entities;

/// <summary>
/// Campos comunes a todas las tablas (RNF-09): UUID, fechas de creación/cambio
/// y borrado lógico para la papelera de 30 días y la sincronización futura.
/// Todas las fechas se guardan en UTC.
/// </summary>
public abstract class EntityBase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    public bool IsDeleted => DeletedAt is not null;
}
