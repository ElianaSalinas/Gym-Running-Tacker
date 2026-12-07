using System.Text;
using GymTracker.Core.Abstractions;
using GymTracker.Core.Entities;
using GymTracker.Core.Training;
using GymTracker.Data.Training;

namespace GymTracker.Data.Tests;

public class ExerciseTests
{
    private const string Fixture = """
        [{"s":"0001","n":"Barbell bench press","t":0,"e":"Barra","b":"Pecho","p":["chest"],"x":["triceps","shoulders"],"i":["Paso 1","Paso 2"]},
         {"s":"0002","n":"Push-up","t":2,"e":"Peso corporal","b":"Pecho","p":["chest"],"x":["triceps"],"i":["Paso"]},
         {"s":"0003","n":"Barbell squat","t":0,"e":"Barra","b":"Piernas","p":["quads"],"x":["glutes"],"i":["Paso"]}]
        """;

    private static Func<Task<Stream>> Open(string json) => () => Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    private static string RealSeedPath()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "GymRunningTracker.slnx"))) dir = Path.GetDirectoryName(dir);
        return Path.Combine(dir!, "src", "GymTracker.App", "Resources", "Raw", "seed", "exercises.json");
    }

    [Fact]
    public async Task Seeder_IsIdempotent_AndLinksMuscles()
    {
        await using var t = new TempDatabase();
        var seeder = new ExerciseSeeder(t.Db, t.Clock);
        Assert.Equal(3, (await seeder.SeedAsync(Open(Fixture))).Value);
        Assert.Equal(0, (await seeder.SeedAsync(Open(Fixture))).Value);

        var repo = new ExerciseRepository(t.Db, t.Clock);
        var bench = MuscleCatalog.DatasetExerciseId("0001");
        var muscles = (await repo.GetMusclesAsync(bench)).Value!;
        Assert.Equal("Pecho", muscles.Single(m => m.Role == MuscleRole.Primary).Muscle.Name);
        Assert.Equal(2, muscles.Count(m => m.Role == MuscleRole.Secondary));
        Assert.Equal("Paso 1\nPaso 2", (await repo.GetAsync(bench)).Value!.Instructions);
    }

    [Fact]
    public async Task RealSeedFile_LoadsCompletely_WithKnownMuscles()
    {
        await using var t = new TempDatabase();
        var path = RealSeedPath();
        var result = await new ExerciseSeeder(t.Db, t.Clock).SeedAsync(() => Task.FromResult<Stream>(File.OpenRead(path)));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(1324, result.Value);

        var c = await t.Db.GetConnectionAsync();
        var orphanLinks = await c.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM ExerciseMuscle em LEFT JOIN MuscleGroup m ON m.Id = em.MuscleGroupId WHERE m.Id IS NULL");
        Assert.Equal(0, orphanLinks);
        var withoutPrimary = await c.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Exercise e WHERE NOT EXISTS (SELECT 1 FROM ExerciseMuscle em WHERE em.ExerciseId = e.Id AND em.Role = 0)");
        Assert.Equal(0, withoutPrimary);
    }

    [Fact]
    public async Task Search_CombinesTextMuscleEquipmentAndType()
    {
        await using var t = new TempDatabase();
        await new ExerciseSeeder(t.Db, t.Clock).SeedAsync(Open(Fixture));
        var repo = new ExerciseRepository(t.Db, t.Clock);

        async Task<string[]> Names(ExerciseFilter f) => (await repo.SearchAsync(f)).Value!.Select(e => e.Name).ToArray();

        Assert.Equal(["Barbell bench press", "Barbell squat"], await Names(new("barbell")));
        Assert.Equal(["Barbell bench press"], await Names(new("bench barbell")));
        Assert.Equal(["Barbell bench press", "Push-up"], await Names(new(MuscleGroupId: MuscleCatalog.IdFor("chest"))));
        Assert.Equal(["Barbell squat"], await Names(new(Equipment: "Barra", MuscleGroupId: MuscleCatalog.IdFor("quads"))));
        Assert.Equal(["Push-up"], await Names(new(Type: ExerciseType.BodyWeight)));
        Assert.Equal(["Barbell squat"], await Names(new("piernas")));
        Assert.Empty(await Names(new("100%")));

        var first = (await repo.SearchAsync(new("bench"))).Value!.Single();
        Assert.Equal("Pecho", first.PrimaryMuscles);
    }

    [Fact]
    public async Task SaveWithMuscles_ReplacesLinks_AndCustomComesFirst()
    {
        await using var t = new TempDatabase();
        await new ExerciseSeeder(t.Db, t.Clock).SeedAsync(Open(Fixture));
        var repo = new ExerciseRepository(t.Db, t.Clock);
        var chest = MuscleCatalog.IdFor("chest");
        var triceps = MuscleCatalog.IdFor("triceps");
        var shoulders = MuscleCatalog.IdFor("shoulders");

        var mine = new Exercise { Name = "Aperturas en máquina", Equipment = "Máquina", IsCustom = true };
        await repo.SaveWithMusclesAsync(mine, [chest], [triceps, chest]); // chest no puede ser secundario a la vez
        var muscles = (await repo.GetMusclesAsync(mine.Id)).Value!;
        Assert.Equal(2, muscles.Count);

        await repo.SaveWithMusclesAsync(mine, [chest], [shoulders]);
        muscles = (await repo.GetMusclesAsync(mine.Id)).Value!;
        Assert.Equal(["Pecho", "Hombros"], muscles.Select(m => m.Muscle.Name));

        var all = (await repo.SearchAsync(new())).Value!;
        Assert.Equal("Aperturas en máquina", all[0].Name);
        Assert.Contains("Máquina", (await repo.ListEquipmentAsync()).Value!);
    }

    [Fact]
    public async Task Search_GivesMediaId_ForCatalogAndVariants()
    {
        await using var t = new TempDatabase();
        await new ExerciseSeeder(t.Db, t.Clock).SeedAsync(Open(Fixture));
        var repo = new ExerciseRepository(t.Db, t.Clock);
        var bench = MuscleCatalog.DatasetExerciseId("0001");
        var chest = MuscleCatalog.IdFor("chest");
        await repo.SaveWithMusclesAsync(new Exercise { Name = "Press banca pausa", IsCustom = true, ParentExerciseId = bench }, [chest], []);
        await repo.SaveWithMusclesAsync(new Exercise { Name = "Mi ejercicio", IsCustom = true }, [chest], []);

        var all = (await repo.SearchAsync(new())).Value!.ToDictionary(e => e.Name, e => e.MediaId);
        Assert.Equal("0001", all["Barbell bench press"]);
        Assert.Equal("0001", all["Press banca pausa"]); // la variante usa la animación del original
        Assert.Equal("", all["Mi ejercicio"]);
    }

    [Theory]
    [InlineData("sentadilla con barra", "Barbell full squat")]
    [InlineData("press banca mancuernas", "Dumbbell bench press")]
    [InlineData("peso muerto", "Barbell deadlift")]
    [InlineData("dominadas", "Pull-up")]
    [InlineData("jalón al pecho", "Cable pulldown")]
    [InlineData("curl biceps", "Dumbbell biceps curl")]
    [InlineData("Bíceps", "Dumbbell biceps curl")]
    [InlineData("elevaciones laterales", "Dumbbell lateral raise")]
    [InlineData("squat", "Barbell full squat")]
    public async Task Search_InSpanish_FindsCatalogExercises(string query, string expected)
    {
        await using var t = new TempDatabase();
        await new ExerciseSeeder(t.Db, t.Clock).SeedAsync(() => Task.FromResult<Stream>(File.OpenRead(RealSeedPath())));
        var repo = new ExerciseRepository(t.Db, t.Clock);
        var names = (await repo.SearchAsync(new ExerciseFilter(Text: query))).Value!.Select(e => e.Name).ToList();
        Assert.Contains(names, n => n.Equals(expected, StringComparison.OrdinalIgnoreCase));
    }
}
