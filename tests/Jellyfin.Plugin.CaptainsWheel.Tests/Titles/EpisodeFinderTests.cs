using Jellyfin.Plugin.CaptainsWheel.Titles;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Querying;
using Moq;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.Titles;

public sealed class EpisodeFinderTests : IDisposable
{
    private static readonly Guid _seriesId = TestTitles.Id(1);

    private readonly JellyfinMocks _jellyfin = new();
    private readonly EpisodeFinder _episodeFinder;

    public EpisodeFinderTests()
    {
        _episodeFinder = new EpisodeFinder(_jellyfin.LibraryManager.Object, _jellyfin.SeriesManager.Object, _jellyfin.UserDataManager.Object);
    }

    public void Dispose() => _jellyfin.Dispose();

    [Fact]
    public void Find_FirstEpisode_IsTheFirstOnTheServerAndNoSpecial()
    {
        _jellyfin.AddSeries(TestTitles.Series(9), TestTitles.Episode(90, 1, 1)); // another series
        _jellyfin.AddSeries(
            TestTitles.Series(1),
            TestTitles.Episode(10, 0, 1),
            TestTitles.Episode(11, null, null),
            TestTitles.Episode(12, 10, 1),
            TestTitles.Episode(13, 2, 4),
            TestTitles.Episode(14, 2, 3));

        var choices = _episodeFinder.Find(_jellyfin.Child, _seriesId)!;

        Assert.Equal(new WheelEpisode(TestTitles.Id(14).ToString("N"), "Episode 14", 2, 3), choices.First);
        Assert.Null(choices.Next);
        Assert.Equal(2, choices.SeasonCount);
    }

    [Fact]
    public void Find_OnlySpecials_StartsWithTheFirstOne()
    {
        _jellyfin.AddSeries(TestTitles.Series(1), TestTitles.Episode(11, 0, 2), TestTitles.Episode(10, 0, 1));

        var choices = _episodeFinder.Find(_jellyfin.Child, _seriesId)!;

        Assert.Equal(1, choices.First.Number);
        Assert.Equal(0, choices.SeasonCount);
    }

    [Fact]
    public void Find_SeriesWithoutEpisodesOrOtherItem_ReturnsNull()
    {
        _jellyfin.AddSeries(TestTitles.Series(1));
        _jellyfin.AddMovie(2);

        Assert.Null(_episodeFinder.Find(_jellyfin.Child, _seriesId));
        Assert.Null(_episodeFinder.Find(_jellyfin.Child, TestTitles.Id(2)));
        Assert.Null(_episodeFinder.Find(_jellyfin.Child, TestTitles.Id(3)));
    }

    // Jellyfin's "Next Up" is the first episode for accounts that have not started a series.
    [Theory]
    [InlineData(10, 0, false)] // not started
    [InlineData(10, 1, true)] // stopped halfway through the first episode
    [InlineData(11, 0, true)] // finished the first episode
    public void Find_NextEpisode_IsOnlyGivenIfTheSeriesWasStarted(int nextUp, long position, bool isExpected)
    {
        var first = TestTitles.Episode(10, 1, 1);
        var second = TestTitles.Episode(11, 1, 2);
        _jellyfin.AddSeries(TestTitles.Series(1), first, second);
        var next = nextUp == 10 ? first : second;
        _jellyfin.SeriesManager
            .Setup(manager => manager.GetNextUp(It.Is<NextUpQuery>(query => query.User == _jellyfin.Child && query.SeriesId == _seriesId && query.EnableResumable), It.IsAny<DtoOptions>()))
            .Returns(new QueryResult<BaseItem>([next]));
        _jellyfin.UserDataManager.Setup(manager => manager.GetUserData(_jellyfin.Child, next)).Returns(new UserItemData { Key = "key", PlaybackPositionTicks = position });

        var choices = _episodeFinder.Find(_jellyfin.Child, _seriesId)!;

        Assert.Equal(isExpected ? next.Id.ToString("N") : null, choices.Next?.Id);
        Assert.Equal(first.Id.ToString("N"), choices.First.Id);
    }
}
