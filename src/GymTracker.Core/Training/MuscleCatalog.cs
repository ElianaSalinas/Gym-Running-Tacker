using System.Security.Cryptography;
using System.Text;
using GymTracker.Core.Entities;

namespace GymTracker.Core.Training;

/// <summary>
/// Grupos musculares fijos. Los Id se derivan de la clave, iguales en todas las instalaciones.
/// Son los 18 músculos que dibuja el mapa corporal de openGym, más flexores de cadera y cuello.
/// </summary>
public static class MuscleCatalog
{
    public static readonly IReadOnlyList<(string Key, string Name, BodyRegion Region)> All =
    [
        ("chest", "Pecho", BodyRegion.Upper),
        ("shoulders", "Hombros", BodyRegion.Upper),
        ("biceps", "Bíceps", BodyRegion.Upper),
        ("triceps", "Tríceps", BodyRegion.Upper),
        ("forearms", "Antebrazos", BodyRegion.Upper),
        ("lats", "Dorsales", BodyRegion.Upper),
        ("upper_back", "Espalda alta", BodyRegion.Upper),
        ("traps", "Trapecio", BodyRegion.Upper),
        ("neck", "Cuello", BodyRegion.Upper),
        ("abs", "Abdominales", BodyRegion.Core),
        ("obliques", "Oblicuos", BodyRegion.Core),
        ("lower_back", "Zona lumbar", BodyRegion.Core),
        ("glutes", "Glúteos", BodyRegion.Lower),
        ("hip_flexors", "Flexores de cadera", BodyRegion.Lower),
        ("quads", "Cuádriceps", BodyRegion.Lower),
        ("hamstrings", "Isquiotibiales", BodyRegion.Lower),
        ("adductors", "Aductores", BodyRegion.Lower),
        ("abductors", "Abductores", BodyRegion.Lower),
        ("calves", "Pantorrillas", BodyRegion.Lower),
        ("cardio", "Sistema cardiovascular", BodyRegion.Core),
    ];

    public static Guid IdFor(string key) =>
        new(MD5.HashData(Encoding.UTF8.GetBytes("gymtracker.muscle." + key)));

    public static IEnumerable<MuscleGroup> CreateSeed(DateTime now) =>
        All.Select((m, i) => new MuscleGroup
        {
            Id = IdFor(m.Key),
            Key = m.Key,
            Name = m.Name,
            Region = m.Region,
            SortOrder = i,
            CreatedAt = now,
            UpdatedAt = now,
        });

    /// <summary>Id estable de un ejercicio del catálogo a partir de su id en el dataset.</summary>
    public static Guid DatasetExerciseId(string sourceId) =>
        new(MD5.HashData(Encoding.UTF8.GetBytes("gymtracker.exercise.dataset." + sourceId)));
}
