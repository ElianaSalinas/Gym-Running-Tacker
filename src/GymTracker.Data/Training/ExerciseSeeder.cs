using System.Text.Json;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Common;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;

namespace GymTracker.Data.Training;

/// <summary>
/// Carga el catálogo de ejercicios (exercises-dataset, MIT) desde el JSON compacto que trae la app.
/// Formato de cada elemento: { s: id, n: nombre, t: tipo, e: equipo, b: zona, p: [músculos principales], x: [secundarios], i: [pasos] }.
/// Solo inserta los que faltan, así que se puede ejecutar en cada arranque.
/// </summary>
public sealed class ExerciseSeeder(AppDatabase db, IClock clock)
{
    private sealed record SeedItem(string s, string n, int t, string e, string b, string[] p, string[] x, string[] i);

    public async Task<Result<int>> SeedAsync(Func<Task<Stream>> openSeed)
    {
        try
        {
            var c = await db.GetConnectionAsync();
            var existing = (await c.QueryScalarsAsync<string>(
                "SELECT SourceId FROM Exercise WHERE Source = ?", Exercise.DatasetSource)).ToHashSet();

            List<SeedItem> items;
            await using (var stream = await openSeed())
                items = await JsonSerializer.DeserializeAsync<List<SeedItem>>(stream) ?? [];

            var missing = items.Where(it => !existing.Contains(it.s)).ToList();
            if (missing.Count == 0) return Result<int>.Ok(0);

            var now = clock.UtcNow;
            await c.RunInTransactionAsync(conn =>
            {
                foreach (var it in missing)
                {
                    var exercise = new Exercise
                    {
                        Id = MuscleCatalog.DatasetExerciseId(it.s),
                        Name = it.n,
                        Type = (ExerciseType)it.t,
                        Equipment = it.e,
                        BodyPart = it.b,
                        Instructions = string.Join('\n', it.i),
                        Source = Exercise.DatasetSource,
                        SourceId = it.s,
                        CreatedAt = now,
                        UpdatedAt = now,
                    };
                    conn.InsertOrReplace(exercise);
                    foreach (var (keys, role) in new[] { (it.p, MuscleRole.Primary), (it.x, MuscleRole.Secondary) })
                        foreach (var key in keys)
                            conn.Insert(new ExerciseMuscle
                            {
                                ExerciseId = exercise.Id,
                                MuscleGroupId = MuscleCatalog.IdFor(key),
                                Role = role,
                                CreatedAt = now,
                                UpdatedAt = now,
                            });
                }
            });
            return Result<int>.Ok(missing.Count);
        }
        catch (Exception ex)
        {
            return Result<int>.Fail($"No se pudo cargar el catálogo de ejercicios: {ex.Message}");
        }
    }
}
