using GymTracker.Core.Abstractions;

namespace GymTracker.App.Services;

/// <summary>Empieza o retoma el entrenamiento desde cualquier pantalla (Entrenar, un día de rutina, Registrar).</summary>
public sealed class SessionLauncher(ISessionRepository sessions, IRoutineRepository routines)
{
    public const string Free = "Entreno libre";

    /// <summary>Si ya hay una sesión en curso, ofrece continuarla en vez de empezar otra.</summary>
    public async Task StartAsync(Guid? dayId, string name, string tabRoute = "")
    {
        var active = await sessions.GetActiveAsync();
        if (active.Value is { } current)
        {
            var go = await Shell.Current.DisplayAlertAsync("Entrenamiento en curso",
                $"Ya tienes «{current.Name}» en curso. Termínalo o descártalo antes de empezar otro.", "Continuar ese", "Cancelar");
            if (go) await OpenAsync(current.Id, tabRoute);
            return;
        }

        var started = await sessions.StartAsync(dayId, name);
        if (!started.IsSuccess)
        {
            await Shell.Current.DisplayAlertAsync("No se pudo empezar", started.Error, "OK");
            return;
        }
        await OpenAsync(started.Value!.Id, tabRoute);
    }

    /// <summary>Menú con los días de todas las rutinas y "Entreno libre". Devuelve false si se canceló.</summary>
    public async Task<bool> PickAndStartAsync(string tabRoute = "")
    {
        var active = await sessions.GetActiveAsync();
        if (active.Value is { } current)
        {
            await OpenAsync(current.Id, tabRoute);
            return true;
        }

        var options = new List<(string Label, Guid? DayId, string Name)>();
        var list = await routines.ListSummariesAsync();
        foreach (var summary in (list.Value ?? []).Where(r => !r.Archived))
        {
            var detail = await routines.GetDetailAsync(summary.Id);
            foreach (var day in detail.Value?.Days ?? [])
                if (day.Exercises.Count > 0)
                    options.Add(($"{summary.Name} · {day.Day.Name}", day.Day.Id, $"{summary.Name} · {day.Day.Name}"));
        }
        options.Add((Free, null, Free));

        var choice = await Shell.Current.CurrentPage.DisplayActionSheetAsync("Empezar entrenamiento", "Cancelar", null,
            options.Select(o => o.Label).ToArray());
        var picked = options.FirstOrDefault(o => o.Label == choice);
        if (picked.Label is null) return false;
        await StartAsync(picked.DayId, picked.Name, tabRoute);
        return true;
    }

    public static Task OpenAsync(Guid sessionId, string tabRoute = "") =>
        Shell.Current.GoToAsync(tabRoute + "session", new Dictionary<string, object> { ["id"] = sessionId });
}
