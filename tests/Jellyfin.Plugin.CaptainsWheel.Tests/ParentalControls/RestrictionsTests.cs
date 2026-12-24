using Jellyfin.Plugin.CaptainsWheel.ParentalControls;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.ParentalControls;

public class RestrictionsTests
{
    [Fact]
    public void Blocks_WithoutRestrictions_ReturnsFalse()
    {
        Assert.False(Restrictions.None.Blocks(TestTitles.WheelTitle(1, "R", "Horror")));
        Assert.False(Restrictions.None.Blocks(TestTitles.WheelTitle(1)));
    }

    [Theory]
    [InlineData("Horror")]
    [InlineData("horror")]
    [InlineData(" HORROR ")]
    public void Blocks_AnyBlockedGenreInAnySpelling_ReturnsTrue(string blockedGenre)
    {
        var restrictions = new Restrictions([blockedGenre], []);

        Assert.True(restrictions.Blocks(TestTitles.WheelTitle(1, null, "Comedy", "Horror")));
        Assert.False(restrictions.Blocks(TestTitles.WheelTitle(1, null, "Comedy")));
    }

    [Fact]
    public void Blocks_BlockedRating_ReturnsTrue()
    {
        var restrictions = new Restrictions([], ["R"]);

        Assert.True(restrictions.Blocks(TestTitles.WheelTitle(1, "r", "Comedy")));
        Assert.False(restrictions.Blocks(TestTitles.WheelTitle(1, "PG", "Comedy")));
        Assert.False(restrictions.Blocks(TestTitles.WheelTitle(1, null, "Comedy")));
    }

    [Fact]
    public void Blocks_EmptyName_MeansMoviesWithoutGenreOrRating()
    {
        Assert.True(new Restrictions([string.Empty], []).Blocks(TestTitles.WheelTitle(1, "PG")));
        Assert.False(new Restrictions([string.Empty], []).Blocks(TestTitles.WheelTitle(1, null, "Comedy")));
        Assert.True(new Restrictions([], [string.Empty]).Blocks(TestTitles.WheelTitle(1, null, "Comedy")));
        Assert.False(new Restrictions([], [string.Empty]).Blocks(TestTitles.WheelTitle(1, "PG")));
    }
}
