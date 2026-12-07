using GymTracker.Core.Entities;

namespace GymTracker.Core.Training;

public sealed record SessionTotals(int SetsDone, double VolumeKg, int Exercises, TimeSpan Duration);

public static class SessionCalculations
{
    /// <summary>Volumen = Σ peso × repeticiones de las series hechas que no son de calentamiento.</summary>
    public static double Volume(IEnumerable<SetEntry> sets) =>
        sets.Where(s => s.IsDone && s.Kind != SetKind.Warmup)
            .Sum(s => (s.WeightKg ?? 0) * (s.Reps ?? 0));

    public static SessionTotals Totals(WorkoutSession session, IReadOnlyList<(SessionExercise Exercise, IReadOnlyList<SetEntry> Sets)> items, DateTime nowUtc)
    {
        var done = items.SelectMany(i => i.Sets).Where(s => s.IsDone).ToList();
        var end = session.EndedAt ?? nowUtc;
        return new SessionTotals(
            done.Count,
            Volume(done),
            items.Count(i => i.Sets.Any(s => s.IsDone)),
            end - session.StartedAt);
    }

    public static string Duration(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00} min" : $"{Math.Max(0, t.Minutes)} min";

    /// <summary>"1:05:09" o "12:09" para el cronómetro de la sesión.</summary>
    public static string Clock(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }

    /// <summary>Validación de una serie antes de marcarla hecha. Devuelve el error o null.</summary>
    public static string? Validate(SetEntry s) =>
        s.WeightKg is < 0 or > 1000 ? "El peso va de 0 a 1.000 kg."
        : s.Reps is < 0 or > 1000 ? "Las repeticiones van de 0 a 1.000."
        : s.Rir is < 0 or > 10 ? "RIR va de 0 a 10."
        : s.Rpe is < 1 or > 10 ? "RPE va de 1 a 10."
        : null;
}
