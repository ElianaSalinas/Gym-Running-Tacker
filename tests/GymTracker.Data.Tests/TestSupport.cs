using GymTracker.Core.Abstractions;
using GymTracker.Data;

namespace GymTracker.Data.Tests;

public sealed class FixedKeyProvider(string key) : IDatabaseKeyProvider
{
    public Task<string> GetOrCreateKeyAsync() => Task.FromResult(key);
}

public sealed class FakeClock : IClock
{
    public DateTime UtcNow { get; set; } = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    public void Advance(TimeSpan by) => UtcNow += by;
}

/// <summary>Base cifrada en un archivo temporal, borrado al terminar.</summary>
public sealed class TempDatabase : IAsyncDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"gymtracker-test-{Guid.NewGuid():N}.db3");
    public FakeClock Clock { get; } = new();
    public AppDatabase Db { get; }

    public TempDatabase(string key = "clave-de-prueba")
    {
        Db = new AppDatabase(Path, new FixedKeyProvider(key));
    }

    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            try { File.Delete(Path + suffix); } catch (IOException) { }
        }
    }
}
