namespace GymTracker.App.Services;

/// <summary>
/// Aviso de fin de descanso que funciona con la pantalla bloqueada (HU-B2):
/// muestra la cuenta atrás en una notificación y vibra al terminar.
/// </summary>
public interface IRestTimer
{
    Task StartAsync(DateTime endsAtUtc, string title);
    void Cancel();
}
