using GymTracker.Data;
using GymTracker.Data.Training;

namespace GymTracker.App.Services;

/// <summary>
/// Tareas de arranque que se ejecutan una sola vez por sesión: vaciar la papelera vencida
/// y cargar el catálogo de ejercicios si falta. Cualquier pantalla puede esperarlas.
/// </summary>
public sealed class StartupTasks(TrashMaintenance trash, ExerciseSeeder seeder)
{
    private Task<string?>? _run;

    /// <summary>Devuelve null si todo fue bien, o el mensaje de error.</summary>
    public Task<string?> EnsureAsync() => _run ??= RunAsync();

    private async Task<string?> RunAsync()
    {
        var purge = await trash.PurgeExpiredAsync();
        if (!purge.IsSuccess) return $"No se pudo abrir la base de datos: {purge.Error}";

        var seed = await seeder.SeedAsync(() => FileSystem.OpenAppPackageFileAsync("seed/exercises.json"));
        return seed.IsSuccess ? null : seed.Error;
    }
}
