using GymTracker.Core.Common;
using GymTracker.Core.Entities;
using GymTracker.Core.Running;

namespace GymTracker.App.Services;

/// <summary>Estado en vivo de la carrera, para la pantalla.</summary>
public sealed record RunLive(
    Guid RunId,
    double DistanceM,
    double MovingSeconds,
    double ElapsedSeconds,
    long Steps,
    double? CurrentPaceSecondsPerKm,
    bool Paused,
    bool HasFix,
    double? AccuracyM,
    IReadOnlyList<GeoSample> Points);

/// <summary>Seguimiento de una carrera con GPS y sensor de pasos (módulo 8).</summary>
public interface IRunTracker
{
    RunLive? Current { get; }
    /// <summary>Cada segundo y con cada punto nuevo, en el hilo principal.</summary>
    event Action<RunLive>? Updated;
    /// <summary>Pide ubicación, pasos y notificaciones. Devuelve un mensaje si falta algo imprescindible.</summary>
    Task<string?> EnsureReadyAsync();
    Task<Result<RunSession>> StartAsync();
    /// <summary>Retoma la carrera activa tras cerrar la app (no hace nada si ya se está siguiendo).</summary>
    Task ResumeActiveAsync();
    void Pause();
    void Resume();
    Task<Result<RunSession>> FinishAsync();
    Task DiscardAsync();
}
