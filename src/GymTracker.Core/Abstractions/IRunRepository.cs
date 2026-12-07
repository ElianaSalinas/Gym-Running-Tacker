using GymTracker.Core.Common;
using GymTracker.Core.Entities;
using GymTracker.Core.Running;

namespace GymTracker.Core.Abstractions;

public interface IRunRepository : IRepository<RunSession>
{
    /// <summary>La carrera en curso o en pausa, si hay.</summary>
    Task<Result<RunSession?>> GetActiveAsync();
    /// <summary>Empieza una carrera. Falla si ya hay una en curso.</summary>
    Task<Result<RunSession>> StartAsync(string name);
    /// <summary>Guarda puntos nuevos y las cifras en vivo, en una transacción (se llama cada pocos segundos).</summary>
    Task<Result> AppendAsync(RunSession run, IReadOnlyList<GeoSample> points);
    Task<Result<IReadOnlyList<GeoSample>>> GetPointsAsync(Guid runId);
    /// <summary>Termina: recalcula distancia, tiempo y desnivel desde los puntos.</summary>
    Task<Result<RunSession>> FinishAsync(Guid runId);
    /// <summary>Carreras terminadas, de la más reciente a la más antigua.</summary>
    Task<Result<IReadOnlyList<RunSession>>> ListFinishedAsync(int limit = 100);
    /// <summary>Carreras terminadas desde una fecha, de la más antigua a la más reciente (gráficos).</summary>
    Task<Result<IReadOnlyList<RunSession>>> ListFinishedSinceAsync(DateTime sinceUtc);
    /// <summary>
    /// Crea o reemplaza una carrera en caminadora con sus tramos (en orden). Las cifras totales
    /// se calculan de los tramos.
    /// </summary>
    Task<Result<RunSession>> SaveTreadmillAsync(RunSession run, IReadOnlyList<RunInterval> intervals);
    /// <summary>Tramos de una carrera en caminadora, en orden.</summary>
    Task<Result<IReadOnlyList<RunInterval>>> GetIntervalsAsync(Guid runId);
}
