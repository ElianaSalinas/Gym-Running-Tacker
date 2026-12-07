using System.Collections.Concurrent;
using System.Text.Json;

namespace GymTracker.App.Services;

/// <summary>
/// Animaciones de los ejercicios del catálogo (© Gym visual). No van dentro de la app ni del repositorio:
/// se descargan del repositorio del dataset la primera vez que se muestran y se guardan solo en este teléfono,
/// a 180×180 y con la atribución obligatoria. Uso personal.
/// </summary>
public sealed class ExerciseMedia(HttpClient http)
{
    public const string Attribution = "Animaciones © Gym visual — https://gymvisual.com/";
    private const string BaseUrl = "https://raw.githubusercontent.com/hasaneyldrm/exercises-dataset/main/videos/";

    private static readonly string Folder = Path.Combine(FileSystem.AppDataDirectory, "exercise-media");
    private readonly ConcurrentDictionary<string, Task<string?>> _pending = new();
    private readonly SemaphoreSlim _parallel = new(4);
    private Task<IReadOnlyDictionary<string, string>>? _map;

    /// <summary>La instancia registrada, para los controles que no reciben dependencias.</summary>
    public static ExerciseMedia? Current => IPlatformApplication.Current?.Services.GetService<ExerciseMedia>();

    /// <summary>Ruta del GIF ya descargado, o null.</summary>
    public string? CachedPath(string mediaId)
    {
        if (string.IsNullOrEmpty(mediaId)) return null;
        var path = PathFor(mediaId);
        return File.Exists(path) ? path : null;
    }

    /// <summary>Ruta local del GIF; lo descarga si hace falta. Null si no tiene animación o no hay conexión.</summary>
    public Task<string?> GetAsync(string mediaId)
    {
        if (string.IsNullOrEmpty(mediaId)) return Task.FromResult<string?>(null);
        if (CachedPath(mediaId) is { } cached) return Task.FromResult<string?>(cached);
        return _pending.GetOrAdd(mediaId, id => DownloadAsync(id, CancellationToken.None));
    }

    private async Task<string?> DownloadAsync(string mediaId, CancellationToken ct)
    {
        try
        {
            var map = await MapAsync();
            if (!map.TryGetValue(mediaId, out var file)) return null;
            await _parallel.WaitAsync(ct);
            try
            {
                var bytes = await http.GetByteArrayAsync(BaseUrl + file, ct);
                Directory.CreateDirectory(Folder);
                var path = PathFor(mediaId);
                var temp = path + ".tmp";
                await File.WriteAllBytesAsync(temp, bytes, ct);
                File.Move(temp, path, overwrite: true);
                return path;
            }
            finally { _parallel.Release(); }
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return null; // sin conexión: se reintenta la próxima vez que se muestre
        }
        finally { _pending.TryRemove(mediaId, out _); }
    }

    /// <summary>Descarga todas las que faltan (para entrenar sin conexión). Devuelve cuántas fallaron.</summary>
    public async Task<int> DownloadAllAsync(IProgress<(int Done, int Total)> progress, CancellationToken ct)
    {
        var ids = (await MapAsync()).Keys.ToList();
        int done = 0, failed = 0;
        await Parallel.ForEachAsync(ids, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, async (id, token) =>
        {
            if (CachedPath(id) is null && await DownloadAsync(id, token) is null) Interlocked.Increment(ref failed);
            progress.Report((Interlocked.Increment(ref done), ids.Count));
        });
        return failed;
    }

    public (int Count, int Total, long Bytes) Usage()
    {
        var total = _map is { IsCompletedSuccessfully: true } m ? m.Result.Count : 1324;
        if (!Directory.Exists(Folder)) return (0, total, 0);
        var files = new DirectoryInfo(Folder).GetFiles("*.gif");
        return (files.Length, total, files.Sum(f => f.Length));
    }

    public void DeleteAll()
    {
        if (Directory.Exists(Folder)) Directory.Delete(Folder, recursive: true);
    }

    private static string PathFor(string mediaId) => Path.Combine(Folder, mediaId + ".gif");

    private Task<IReadOnlyDictionary<string, string>> MapAsync() => _map ??= LoadMapAsync();

    /// <summary>Id del catálogo → nombre del GIF en el dataset (p. ej. "0025" → "0025-EIeI8Vf.gif").</summary>
    private static async Task<IReadOnlyDictionary<string, string>> LoadMapAsync()
    {
        await using var stream = await FileSystem.OpenAppPackageFileAsync("seed/exercise-media.json");
        var raw = await JsonSerializer.DeserializeAsync<Dictionary<string, string>>(stream) ?? [];
        return raw.ToDictionary(kv => kv.Key, kv => $"{kv.Key}-{kv.Value}.gif");
    }
}
