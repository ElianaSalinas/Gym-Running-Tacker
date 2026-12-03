using GymTracker.Core.Abstractions;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;

namespace GymTracker.Data;

/// <summary>
/// Vacía la papelera de todas las tablas: borra para siempre lo que lleva
/// más de 30 días borrado (RF-01). Se ejecuta al abrir la app.
/// </summary>
public sealed class TrashMaintenance(AppDatabase db, IClock clock)
{
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    public async Task<Result<int>> PurgeExpiredAsync()
    {
        try
        {
            var now = clock.UtcNow;
            var cutoff = now - Retention;
            var total = 0;
            var c = await db.GetConnectionAsync();
            await c.RunInTransactionAsync(conn =>
            {
                foreach (var type in EntityRegistry.All.Where(t => typeof(EntityBase).IsAssignableFrom(t)))
                {
                    var map = conn.GetMapping(type);
                    var expired = conn
                        .Query(map, $"SELECT * FROM \"{map.TableName}\" WHERE DeletedAt IS NOT NULL AND DeletedAt < ?", cutoff)
                        .Cast<EntityBase>()
                        .Select(e => e.Id)
                        .ToList();
                    foreach (var id in expired)
                    {
                        conn.Execute($"DELETE FROM \"{map.TableName}\" WHERE Id = ?", id);
                        conn.Insert(new ChangeLogEntry { TableName = map.TableName, RowId = id, Op = ChangeOp.Purge, ChangedAt = now });
                    }
                    total += expired.Count;
                }
            });
            return Result<int>.Ok(total);
        }
        catch (Exception ex)
        {
            return Result<int>.Fail(ex.Message);
        }
    }
}
