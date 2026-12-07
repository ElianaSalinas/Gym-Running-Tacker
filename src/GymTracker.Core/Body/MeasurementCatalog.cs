using System.Security.Cryptography;
using System.Text;
using GymTracker.Core.Entities;

namespace GymTracker.Core.Body;

/// <summary>
/// Medidas que trae la app (RF-08). Sus Id se derivan de la clave, así que son iguales
/// en todas las instalaciones y una copia exportada se puede importar en otro teléfono.
/// </summary>
public static class MeasurementCatalog
{
    public const string Weight = "weight";
    public const string BodyFat = "body_fat";
    public const string MuscleMass = "muscle_mass";

    public static readonly IReadOnlyList<(string Key, string Name, MeasurementKind Kind)> BuiltIn =
    [
        (Weight, "Peso", MeasurementKind.Mass),
        (BodyFat, "Grasa corporal", MeasurementKind.Percent),
        (MuscleMass, "Masa muscular", MeasurementKind.Mass),
        ("neck", "Cuello", MeasurementKind.Length),
        ("shoulders", "Hombros", MeasurementKind.Length),
        ("chest", "Pecho", MeasurementKind.Length),
        ("waist", "Cintura", MeasurementKind.Length),
        ("abdomen", "Abdomen", MeasurementKind.Length),
        ("hips", "Cadera", MeasurementKind.Length),
        ("arm", "Brazo", MeasurementKind.Length),
        ("forearm", "Antebrazo", MeasurementKind.Length),
        ("thigh", "Muslo", MeasurementKind.Length),
        ("calf", "Pantorrilla", MeasurementKind.Length),
    ];

    public static Guid IdFor(string key) =>
        new(MD5.HashData(Encoding.UTF8.GetBytes("gymtracker.measurement." + key)));

    public static Guid WeightId { get; } = IdFor(Weight);

    public static IEnumerable<MeasurementType> CreateSeed(DateTime now) =>
        BuiltIn.Select((m, i) => new MeasurementType
        {
            Id = IdFor(m.Key),
            Key = m.Key,
            Name = m.Name,
            Kind = m.Kind,
            SortOrder = i,
            CreatedAt = now,
            UpdatedAt = now,
        });
}
