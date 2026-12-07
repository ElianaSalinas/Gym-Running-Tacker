namespace GymTracker.App.Services;

/// <summary>
/// Ejecuta una acción de pantalla dejando rastro en logcat (etiqueta DOTNET, "[GymTracker]") y
/// mostrando un aviso si algo falla, en vez de que el botón parezca no hacer nada.
/// </summary>
public static class UiGuard
{
    public static void Log(string message) => Console.WriteLine($"[GymTracker] {message}");

    public static async Task RunAsync(string what, Func<Task> action)
    {
        Log($"{what}: inicio");
        try
        {
            await action();
            Log($"{what}: fin");
        }
        catch (Exception ex)
        {
            Log($"{what}: ERROR {ex}");
            await AlertAsync("Algo falló", $"{what}: {ex.Message}");
        }
    }

    /// <summary>Avisa de un error devuelto por un repositorio (Result.Fail).</summary>
    public static Task AlertAsync(string title, string message)
    {
        Log($"{title}: {message}");
        var page = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
        return page is null ? Task.CompletedTask : page.DisplayAlertAsync(title, message, "OK");
    }

    /// <summary>Confirmación Sí/No sobre la página visible.</summary>
    public static Task<bool> ConfirmAsync(string title, string message, string accept, string cancel = "Cancelar")
    {
        var page = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
        return page is null ? Task.FromResult(false) : page.DisplayAlertAsync(title, message, accept, cancel);
    }
}
