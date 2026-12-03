using GymTracker.Core.Abstractions;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;
using SQLite;

namespace GymTracker.Data;

/// <summary>
/// Repositorio genérico. Cada escritura es transaccional y deja una fila en ChangeLogEntry (RNF-02, RNF-09).
/// </summary>
public class SqliteRepository<T> : IRepository<T> where T : EntityBase, new()
{
    private static readonly string Table = typeof(T).Name;

    private readonly AppDatabase _db;
    private readonly IClock _clock;

    public SqliteRepository(AppDatabase db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public Task<Result<T>> GetAsync(Guid id) => Run(async c =>
    {
        var row = await c.FindAsync<T>(id);
        return row is null ? Result<T>.Fail($"{Table} {id} no existe") : Result<T>.Ok(row);
    });

    public Task<Result<IReadOnlyList<T>>> ListAsync() => Run(async c =>
    {
        IReadOnlyList<T> rows = await c.QueryAsync<T>($"SELECT * FROM \"{Table}\" WHERE DeletedAt IS NULL ORDER BY CreatedAt");
        return Result<IReadOnlyList<T>>.Ok(rows);
    });

    public Task<Result<IReadOnlyList<T>>> ListTrashAsync() => Run(async c =>
    {
        IReadOnlyList<T> rows = await c.QueryAsync<T>($"SELECT * FROM \"{Table}\" WHERE DeletedAt IS NOT NULL ORDER BY DeletedAt DESC");
        return Result<IReadOnlyList<T>>.Ok(rows);
    });

    public Task<Result<T>> SaveAsync(T entity) => Run(async c =>
    {
        var now = _clock.UtcNow;
        await c.RunInTransactionAsync(db =>
        {
            var existing = db.Find<T>(entity.Id);
            entity.UpdatedAt = now;
            if (existing is null)
            {
                entity.CreatedAt = now;
                db.Insert(entity);
                Log(db, entity.Id, ChangeOp.Insert, now);
            }
            else
            {
                entity.CreatedAt = existing.CreatedAt;
                db.Update(entity);
                Log(db, entity.Id, ChangeOp.Update, now);
            }
        });
        return Result<T>.Ok(entity);
    });

    public Task<Result> DeleteAsync(Guid id) => SetDeleted(id, deleted: true);

    public Task<Result> RestoreAsync(Guid id) => SetDeleted(id, deleted: false);

    public Task<Result<int>> PurgeTrashAsync() => Run(async c =>
    {
        var now = _clock.UtcNow;
        var cutoff = now - IRepository<T>.TrashRetention;
        var purged = 0;
        await c.RunInTransactionAsync(db =>
        {
            var expired = db.Query<T>($"SELECT * FROM \"{Table}\" WHERE DeletedAt IS NOT NULL AND DeletedAt < ?", cutoff);
            foreach (var row in expired)
            {
                db.Delete<T>(row.Id);
                Log(db, row.Id, ChangeOp.Purge, now);
            }
            purged = expired.Count;
        });
        return Result<int>.Ok(purged);
    });

    private Task<Result> SetDeleted(Guid id, bool deleted) => Run(async c =>
    {
        var now = _clock.UtcNow;
        var found = false;
        await c.RunInTransactionAsync(db =>
        {
            var row = db.Find<T>(id);
            if (row is null) return;
            found = true;
            row.DeletedAt = deleted ? now : null;
            row.UpdatedAt = now;
            db.Update(row);
            Log(db, id, deleted ? ChangeOp.Delete : ChangeOp.Restore, now);
        });
        return found ? Result.Ok() : Result.Fail($"{Table} {id} no existe");
    });

    private static void Log(SQLiteConnection db, Guid rowId, ChangeOp op, DateTime at) =>
        db.Insert(new ChangeLogEntry { TableName = Table, RowId = rowId, Op = op, ChangedAt = at });

    private async Task<Result> Run(Func<SQLiteAsyncConnection, Task<Result>> action)
    {
        try { return await action(await _db.GetConnectionAsync()); }
        catch (Exception ex) { return Result.Fail(ex.Message); }
    }

    private async Task<Result<TValue>> Run<TValue>(Func<SQLiteAsyncConnection, Task<Result<TValue>>> action)
    {
        try { return await action(await _db.GetConnectionAsync()); }
        catch (Exception ex) { return Result<TValue>.Fail(ex.Message); }
    }
}
