namespace GymTracker.Core.Abstractions;

/// <summary>Reloj inyectable para que las pruebas controlen la fecha.</summary>
public interface IClock
{
    DateTime UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
