using Jellyfin.Plugin.CaptainsWheel.Spins;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.Spins;

public class SpinPolicyTests
{
    [Fact]
    public void Allows_OnlySpinsForCurrentControlsAndMovies()
    {
        var policy = new SpinPolicy("current", [TestTitles.WheelTitle(1), TestTitles.WheelTitle(2)]);

        Assert.True(policy.HasMovies);
        Assert.True(policy.Allows(new Spin(TestTitles.Id(1), "current")));
        Assert.False(policy.Allows(new Spin(TestTitles.Id(1), "outdated")));
        Assert.False(policy.Allows(new Spin(TestTitles.Id(3), "current")));
        Assert.False(policy.Allows(null));
    }
}
