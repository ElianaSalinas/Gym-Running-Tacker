using GymTracker.Core.Abstractions;
using GymTracker.Core.Activity;

namespace GymTracker.App.Services;

/// <summary>
/// Trae de Health Connect los totales diarios a la tabla local. La primera vez de cada arranque lee 30 días
/// (lo máximo sin permiso de historial); después, solo hoy y ayer, como mucho cada 2 minutos.
/// </summary>
public sealed class ActivitySync(IHealthDataSource health, IActivityRepository activity)
{
    private DateTime _lastUtc;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<(HealthStatus Status, string? Error)> SyncAsync(bool force = false)
    {
        HealthStatus status;
        try { status = await health.GetStatusAsync(); }
        catch { return (HealthStatus.Unavailable, null); }
        if (status != HealthStatus.Ready) return (status, null);

        await _gate.WaitAsync();
        try
        {
            if (!force && DateTime.UtcNow - _lastUtc < TimeSpan.FromMinutes(2)) return (status, null);
            var today = DateTime.Today;
            var from = today.AddDays(_lastUtc == default ? -29 : -1);
            var read = await health.ReadDailyAsync(from, today);
            if (!read.IsSuccess) return (status, read.Error);
            var saved = await activity.ApplySyncAsync(read.Value!);
            if (!saved.IsSuccess) return (status, saved.Error);
            _lastUtc = DateTime.UtcNow;
            return (status, null);
        }
        finally
        {
            _gate.Release();
        }
    }
}
