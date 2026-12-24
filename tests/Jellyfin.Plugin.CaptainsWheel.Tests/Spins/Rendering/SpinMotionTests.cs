using Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.Spins.Rendering;

public class SpinMotionTests
{
    private const double Stop = 80.25;

    [Fact]
    public void GetPosition_StartsAtZeroAndRestsAtStop()
    {
        Assert.Equal(0, SpinMotion.GetPosition(0, Stop));
        Assert.Equal(Stop, SpinMotion.GetPosition(SpinMotion.SpinSeconds, Stop));
        Assert.Equal(Stop, SpinMotion.GetPosition(SpinMotion.TotalSeconds, Stop));
    }

    [Fact]
    public void GetPosition_OnlyMovesForwardAndSlowsDown()
    {
        var positions = Enumerable.Range(0, SpinMotion.LastSpinFrame + 1)
            .Select(frame => SpinMotion.GetPosition(frame / (double)SpinMotion.FrameRate, Stop))
            .ToList();
        var steps = positions.Zip(positions.Skip(1), (current, next) => next - current).ToList();

        Assert.All(steps, step => Assert.True(step > 0));
        Assert.All(steps.Zip(steps.Skip(1)), pair => Assert.True(pair.Second < pair.First));
    }

    [Fact]
    public void GetPosition_CrossesFiveSlicesInTheLastTwoSeconds()
        => Assert.Equal(Stop - 5, SpinMotion.GetPosition(SpinMotion.SpinSeconds - 2, Stop), tolerance: 0.001);

    [Theory]
    [InlineData(0)]
    [InlineData(0.5)]
    [InlineData(40)]
    [InlineData(80.25)]
    public void GetTime_IsTheInverseOfGetPosition(double position)
        => Assert.Equal(position, SpinMotion.GetPosition(SpinMotion.GetTime(position, Stop), Stop), tolerance: 0.000001);

    [Fact]
    public void GetTime_PositionOutsideTheSpin_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SpinMotion.GetTime(-1, Stop));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpinMotion.GetTime(Stop + 1, Stop));
    }
}
