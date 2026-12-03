namespace GymTracker.Core.Abstractions;

/// <summary>Entrega la clave de cifrado de la base de datos (en Android, desde SecureStorage/Keystore).</summary>
public interface IDatabaseKeyProvider
{
    Task<string> GetOrCreateKeyAsync();
}
