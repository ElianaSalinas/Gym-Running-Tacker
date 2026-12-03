namespace GymTracker.Core.Entities;

public enum ChangeOp { Insert = 0, Update = 1, Delete = 2, Restore = 3, Purge = 4 }

/// <summary>Registro de cambios por fila, base para la sincronización futura.</summary>
public class ChangeLogEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string TableName { get; set; } = "";
    public Guid RowId { get; set; }
    public ChangeOp Op { get; set; }
    public DateTime ChangedAt { get; set; }
}
