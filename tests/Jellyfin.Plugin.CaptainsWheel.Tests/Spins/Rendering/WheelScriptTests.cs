using Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.Spins.Rendering;

public class WheelScriptTests
{
    [Fact]
    public void Create_RevealsTheWinnerAtTheEnd()
    {
        var script = Create("Akira", hasPoster: false);

        var lastEvent = script.TrimEnd().Split('\n')[^1];
        Assert.StartsWith("Dialogue: 4,0:00:07.39,0:00:11.49,T", lastEvent, StringComparison.Ordinal);
        Assert.Contains("Akira", lastEvent, StringComparison.Ordinal);
        Assert.Contains("2000, 1 h 30 min", lastEvent, StringComparison.Ordinal);
    }

    // In this format braces start a command and a backslash names it.
    [Fact]
    public void Create_TitleWithCommands_IsNeutralized()
    {
        var script = Create("{\\p1}m 0 0 l 100 100{\\p0}\nDialogue: 9", hasPoster: true);

        Assert.DoesNotContain("{\\p1}m", script, StringComparison.Ordinal);
        Assert.DoesNotContain("\nDialogue: 9", script, StringComparison.Ordinal);
        Assert.Contains("(/p1)m 0 0 l 100 100(/p0) Dialogue: 9", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_LongTitle_IsCut()
        => Assert.DoesNotContain(new string('x', 100), Create(new string('x', 500), hasPoster: false), StringComparison.Ordinal);

    [Fact]
    public void Create_WithoutTitles_Throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => WheelScript.Create(TestTitles.WheelTitle(1), [], 80, false));

    private static string Create(string winnerTitle, bool hasPoster)
    {
        var winner = TestTitles.WheelTitle(1) with { Name = winnerTitle };
        var titles = Enumerable.Range(0, 104).Select(i => i == SpinMotion.SlicesPassed ? winnerTitle : $"Other {i}").ToList();
        return WheelScript.Create(winner, titles, SpinMotion.SlicesPassed, hasPoster);
    }
}
