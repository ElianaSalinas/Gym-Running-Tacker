namespace GymTracker.Core.Entities;

public enum RunStatus { Active = 0, Paused = 1, Finished = 2 }

/// <summary>
/// Una carrera con GPS (módulo 8). Las cifras se recalculan desde los puntos al terminar;
/// durante la carrera se guardan las del seguimiento en vivo para recuperarla si la app se cierra.
/// </summary>
public class RunSession : EntityBase
{
    public string Name { get; set; } = "";
    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public RunStatus Status { get; set; }
    public double DistanceM { get; set; }
    /// <summary>Tiempo en movimiento (sin pausas ni paradas).</summary>
    public double MovingSeconds { get; set; }
    /// <summary>Tiempo con el cronómetro en marcha (sin las pausas manuales).</summary>
    public double ElapsedSeconds { get; set; }
    public double ElevationGainM { get; set; }
    /// <summary>Pasos del sensor del teléfono durante la carrera (0 si no hay sensor o permiso).</summary>
    public long Steps { get; set; }
    public string Notes { get; set; } = "";

    public bool IsActive => Status != RunStatus.Finished;
}

/// <summary>Un punto GPS de una carrera. Segment sube tras cada pausa: entre segmentos no se une la línea.</summary>
public class RunPoint : EntityBase
{
    public Guid RunId { get; set; }
    public int Seq { get; set; }
    public DateTime Time { get; set; }
    public double Lat { get; set; }
    public double Lon { get; set; }
    public double? Altitude { get; set; }
    public double Accuracy { get; set; }
    public int Segment { get; set; }
}
