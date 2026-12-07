namespace GymTracker.Core.Entities;

public enum ActivitySource { HealthConnect = 0, Manual = 1 }

/// <summary>
/// Actividad de un día (una fila por día). Copia local de Health Connect, o lo escrito a mano;
/// lo manual no se sobrescribe al sincronizar (RF-09).
/// </summary>
public class DailyActivity : EntityBase
{
    /// <summary>Día del calendario local (hora 00:00).</summary>
    public DateTime Day { get; set; }
    public long Steps { get; set; }
    public double DistanceM { get; set; }
    public double ActiveKcal { get; set; }
    public double ActiveMin { get; set; }
    public ActivitySource Source { get; set; }
    public DateTime? SyncedAt { get; set; }
}
