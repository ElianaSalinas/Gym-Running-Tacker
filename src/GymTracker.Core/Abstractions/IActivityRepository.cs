using GymTracker.Core.Activity;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;

namespace GymTracker.Core.Abstractions;

public interface IActivityRepository
{
    Task<Result<DailyActivity?>> GetDayAsync(DateTime day);
    /// <summary>Días entre from y to (incluidos) que tienen registro, por fecha.</summary>
    Task<Result<IReadOnlyList<DailyActivity>>> ListAsync(DateTime from, DateTime to);
    /// <summary>Guarda a mano los datos de un día; desde ahí la sincronización no lo toca.</summary>
    Task<Result<DailyActivity>> SaveManualAsync(DateTime day, long steps, double distanceM, double activeKcal, double activeMin);
    /// <summary>Vuelve a usar Health Connect para un día registrado a mano.</summary>
    Task<Result> ClearManualAsync(DateTime day);
    /// <summary>Guarda lo leído de Health Connect, salvo en días registrados a mano. Devuelve cuántos días cambió.</summary>
    Task<Result<int>> ApplySyncAsync(IReadOnlyList<ActivitySample> samples);
}

/// <summary>Lectura de pasos del sistema (Health Connect en Android).</summary>
public interface IHealthDataSource
{
    Task<HealthStatus> GetStatusAsync();
    /// <summary>Muestra el diálogo de permisos de Health Connect. Devuelve el estado tras responder.</summary>
    Task<HealthStatus> RequestPermissionAsync();
    /// <summary>Abre Play Store para instalar o actualizar Health Connect.</summary>
    void OpenInstall();
    /// <summary>Abre los ajustes de Health Connect (para cambiar permisos).</summary>
    void OpenSettings();
    /// <summary>Totales por día local entre from y to (incluidos).</summary>
    Task<Result<IReadOnlyList<ActivitySample>>> ReadDailyAsync(DateTime from, DateTime to, CancellationToken ct = default);
}
