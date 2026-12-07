using GymTracker.Core.Abstractions;
using SQLite;

namespace GymTracker.Data;

/// <summary>
/// Conexión única y compartida a la base SQLite cifrada (SQLite3 Multiple Ciphers).
/// Se abre la primera vez que se pide y aplica las migraciones pendientes.
/// </summary>
public sealed class AppDatabase : IAsyncDisposable
{
    public const SQLiteOpenFlags OpenFlags =
        SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.SharedCache;

    static AppDatabase() => SQLitePCL.Batteries_V2.Init();

    /// <summary>Todas las tablas (las de datos y el registro de cambios), con Id como clave primaria.</summary>
    private static IEnumerable<Type> MappedTypes => EntityRegistry.All.Append(typeof(Core.Entities.ChangeLogEntry));

    private readonly string _path;
    private readonly IDatabaseKeyProvider _keyProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private SQLiteAsyncConnection? _connection;

    public AppDatabase(string path, IDatabaseKeyProvider keyProvider)
    {
        _path = path;
        _keyProvider = keyProvider;
    }

    public string Path => _path;

    public async Task<SQLiteAsyncConnection> GetConnectionAsync()
    {
        if (_connection is not null) return _connection;

        await _gate.WaitAsync();
        try
        {
            if (_connection is not null) return _connection;

            var key = await _keyProvider.GetOrCreateKeyAsync();
            var options = new SQLiteConnectionString(_path, OpenFlags, storeDateTimeAsTicks: true, key: key);
            var connection = new SQLiteAsyncConnection(options);

            // Con una clave incorrecta SQLite falla aquí ("file is not a database").
            await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM sqlite_master");
            await connection.ExecuteScalarAsync<string>("PRAGMA journal_mode = WAL");
            await connection.RunInTransactionAsync(_ => { });
            // sqlite-net guarda en una caché de todo el proceso cómo es cada tabla. Si la primera vez que la usa
            // no es un CreateTable (base ya migrada), la registra sin clave primaria: editar y borrar fallan
            // ("has no PK") y Find(id) devuelve otra fila. Se registran todas con Id como clave antes de nada.
            var sync = connection.GetConnection();
            foreach (var type in MappedTypes)
                sync.GetMapping(type, CreateFlags.ImplicitPK);
            Migrations.Apply(sync);

            _connection = connection;
            return connection;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.CloseAsync();
            _connection = null;
        }
        _gate.Dispose();
    }
}
