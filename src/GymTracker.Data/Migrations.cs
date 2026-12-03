using GymTracker.Core.Entities;
using SQLite;

namespace GymTracker.Data;

/// <summary>
/// Migraciones del esquema. La versión vive en PRAGMA user_version.
/// Nunca se edita una migración ya publicada: se añade una nueva al final.
/// </summary>
public static class Migrations
{
    public static readonly IReadOnlyList<(int Version, Action<SQLiteConnection> Apply)> All =
    [
        (1, db =>
        {
            db.CreateTable<UserProfile>(CreateFlags.ImplicitPK);
            db.CreateTable<ChangeLogEntry>(CreateFlags.ImplicitPK);
            db.Execute("CREATE INDEX IF NOT EXISTS ix_changelog_row ON ChangeLogEntry(RowId)");
        }),
    ];

    public static int LatestVersion => All[^1].Version;

    /// <summary>Aplica en orden las migraciones pendientes, cada una en su transacción.</summary>
    public static void Apply(SQLiteConnection db)
    {
        var current = db.ExecuteScalar<int>("PRAGMA user_version");
        foreach (var (version, apply) in All)
        {
            if (version <= current) continue;
            db.RunInTransaction(() =>
            {
                apply(db);
                db.Execute($"PRAGMA user_version = {version}");
            });
        }
    }
}
