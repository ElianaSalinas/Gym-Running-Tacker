namespace GymTracker.App.Services;

/// <summary>Clave propia de USDA FoodData Central (opcional), guardada en el almacén seguro.</summary>
public sealed class FoodSearchSettings
{
    private const string Key = "usda_api_key";

    public async Task<string?> GetUsdaKeyAsync()
    {
        try { return await SecureStorage.Default.GetAsync(Key); }
        catch { return null; }
    }

    public async Task SetUsdaKeyAsync(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) SecureStorage.Default.Remove(Key);
        else await SecureStorage.Default.SetAsync(Key, key.Trim());
    }
}
