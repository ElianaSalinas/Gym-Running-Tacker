using GymTracker.Core.Training;

namespace GymTracker.Core.Tests;

public class ExerciseSearchTests
{
    [Fact]
    public void Terms_TranslateSpanish_KeepOriginal_AndDropFillerWords()
    {
        var groups = ExerciseSearch.Terms("Sentadillas con Mancuerna");
        Assert.Equal(2, groups.Count);
        Assert.Contains("squat", groups[0]);
        Assert.Contains("sentadillas", groups[0]);
        Assert.Contains("dumbbell", groups[1]);
    }

    [Fact]
    public void Terms_PhrasesAndAccents()
    {
        var groups = ExerciseSearch.Terms("peso muerto rumano");
        Assert.Equal(["deadlift"], groups[0]);
        Assert.Contains("romanian", groups[1]);
        Assert.Contains("pulldown", ExerciseSearch.Terms("Jalón")[0]);
        Assert.Equal("jalon", ExerciseSearch.Normalize("Jalón"));
        Assert.Empty(ExerciseSearch.Terms("  "));
    }
}
