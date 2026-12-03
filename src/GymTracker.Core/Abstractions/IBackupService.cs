using GymTracker.Core.Common;

namespace GymTracker.Core.Abstractions;

/// <summary>Exportación e importación de todos los datos (RF-12, HU-X1).</summary>
public interface IBackupService
{
    /// <summary>Escribe un JSON completo con todas las tablas, incluida la papelera.</summary>
    Task<Result> ExportJsonAsync(Stream destination);

    /// <summary>Escribe un ZIP con un CSV por tabla.</summary>
    Task<Result> ExportCsvZipAsync(Stream destination);

    /// <summary>Importa un JSON exportado. Las filas con el mismo Id se reemplazan.</summary>
    Task<Result<int>> ImportJsonAsync(Stream source);
}
