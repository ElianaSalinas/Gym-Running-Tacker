using GymTracker.Core.Common;

namespace GymTracker.Core.Tests;

public class ResultTests
{
    [Fact]
    public void Ok_CarriesValue()
    {
        var r = Result<int>.Ok(5);
        Assert.True(r.IsSuccess);
        Assert.Equal(5, r.Value);
        Assert.Null(r.Error);
    }

    [Fact]
    public void Fail_CarriesError()
    {
        var r = Result.Fail("boom");
        Assert.False(r.IsSuccess);
        Assert.Equal("boom", r.Error);
    }
}
