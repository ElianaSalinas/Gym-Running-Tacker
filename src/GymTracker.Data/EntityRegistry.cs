using GymTracker.Core.Entities;

namespace GymTracker.Data;

/// <summary>
/// Todas las tablas de la app. La exportación, la importación y la
/// creación de tablas recorren esta lista: al añadir una entidad nueva, se agrega aquí
/// y se crea en una migración nueva en <see cref="Migrations"/>.
/// </summary>
public static class EntityRegistry
{
    public static readonly IReadOnlyList<Type> All =
    [
        typeof(UserProfile),
        typeof(ChangeLogEntry),
    ];
}
