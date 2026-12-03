using GymTracker.Core.Common;
using GymTracker.Core.Entities;

namespace GymTracker.Core.Abstractions;

/// <summary>
/// Acceso a una tabla. Borrar es lógico (va a la papelera); la purga elimina
/// definitivamente lo que lleva más de <see cref="TrashRetention"/> en la papelera.
/// </summary>
public interface IRepository<T> where T : EntityBase, new()
{
    static TimeSpan TrashRetention => TimeSpan.FromDays(30);

    Task<Result<T>> GetAsync(Guid id);
    Task<Result<IReadOnlyList<T>>> ListAsync();
    Task<Result<IReadOnlyList<T>>> ListTrashAsync();
    Task<Result<T>> SaveAsync(T entity);
    Task<Result> DeleteAsync(Guid id);
    Task<Result> RestoreAsync(Guid id);
    Task<Result<int>> PurgeTrashAsync();
}
