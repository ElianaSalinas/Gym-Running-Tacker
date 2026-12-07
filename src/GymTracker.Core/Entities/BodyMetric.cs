namespace GymTracker.Core.Entities;

public enum MetricSource { Manual = 0, HealthConnect = 1 }

/// <summary>Un valor medido. Una sola tabla para todas las medidas (sección 12 del plan).</summary>
public class BodyMetric : EntityBase
{
    public Guid MeasurementTypeId { get; set; }
    /// <summary>Momento de la medida, en UTC.</summary>
    public DateTime MeasuredAt { get; set; }
    /// <summary>Valor en SI: kg, cm o porcentaje según el tipo.</summary>
    public double ValueSi { get; set; }
    public MetricSource Source { get; set; }
    public string Note { get; set; } = "";
}
