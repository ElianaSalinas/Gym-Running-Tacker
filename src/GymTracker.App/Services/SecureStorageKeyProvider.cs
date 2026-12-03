using System.Security.Cryptography;
using GymTracker.Core.Abstractions;

namespace GymTracker.App.Services;

/// <summary>
/// Clave de la base de datos: 256 bits aleatorios generados en la primera ejecución
/// y guardados en SecureStorage (Android Keystore). No depende de ninguna contraseña.
/// </summary>
public sealed class SecureStorageKeyProvider : IDatabaseKeyProvider
{
    private const string StorageKey = "db_encryption_key_v1";
    private string? _cached;

    public async Task<string> GetOrCreateKeyAsync()
    {
        if (_cached is not null) return _cached;

        var key = await SecureStorage.Default.GetAsync(StorageKey);
        if (string.IsNullOrEmpty(key))
        {
            key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            await SecureStorage.Default.SetAsync(StorageKey, key);
        }
        return _cached = key;
    }
}
