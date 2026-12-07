using GymTracker.Core.Common;
using GymTracker.Core.Entities;

namespace GymTracker.Core.Abstractions;

public interface IBodyMetricRepository : IRepository<BodyMetric>
{
    /// <summary>Medidas de un tipo (sin las de la papelera), de la más antigua a la más reciente.</summary>
    Task<Result<IReadOnlyList<BodyMetric>>> ListForTypeAsync(Guid measurementTypeId, DateTime? sinceUtc = null);

    /// <summary>La última medida de cada tipo, por Id de tipo.</summary>
    Task<Result<IReadOnlyDictionary<Guid, BodyMetric>>> LatestPerTypeAsync();
}
