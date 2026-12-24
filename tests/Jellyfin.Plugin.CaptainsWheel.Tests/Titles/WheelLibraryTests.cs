using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.CaptainsWheel.ParentalControls;
using Jellyfin.Plugin.CaptainsWheel.Titles;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Moq;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.Titles;

public sealed class WheelLibraryTests : IDisposable
{
    private readonly User _user = new("child", "auth", "reset");
    private readonly TemporaryFolder _folder = new();
    private readonly Mock<ILibraryManager> _libraryManager = new();
    private readonly ControlStore _controlStore;
    private readonly WheelLibrary _wheelLibrary;

    public WheelLibraryTests()
    {
        _controlStore = new ControlStore(_folder.ApplicationPaths);
        _wheelLibrary = new WheelLibrary(_libraryManager.Object, Mock.Of<IUserDataManager>(), _controlStore);
        SetMovies(
            TestTitles.LibraryItem(1, "PG", "Comedy"),
            TestTitles.LibraryItem(2, "PG", "Horror"),
            TestTitles.LibraryItem(3, "R", "Comedy"));
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void GetWheel_AppliesRestrictionsOfEveryoneAndOfTheAccount()
    {
        Assert.Equal(3, _wheelLibrary.GetWheel(_user).Count);

        _controlStore.SetEveryone(new Restrictions(["Horror"], []));
        _controlStore.SetRestrictions(_user.Id, new Restrictions([], ["R"]));

        Assert.Equal(["Movie 1"], _wheelLibrary.GetWheel(_user).Select(title => title.Name));
        Assert.Equal(["Movie 1"], _wheelLibrary.GetMovieWheel(_user).Select(title => title.Name));
        Assert.Equal(3, _wheelLibrary.GetTitles(_user).Count);
    }

    // Jellyfin only applies library access and its own rating limits if it knows the user.
    [Fact]
    public void GetWheel_QueriesTheLibraryAsTheAccount()
    {
        _wheelLibrary.GetWheel(_user);

        _libraryManager.Verify(manager => manager.GetItemList(It.Is<InternalItemsQuery>(query => query.User == _user)), Times.Once);
    }

    // TV apps play a video of the wheel followed by the winner, which only works for a movie.
    [Fact]
    public void GetMovieWheel_OnlyQueriesMovies()
    {
        _wheelLibrary.GetMovieWheel(_user);

        _libraryManager.Verify(manager => manager.GetItemList(It.Is<InternalItemsQuery>(query => query.IncludeItemTypes.SequenceEqual(new[] { BaseItemKind.Movie }))), Times.Once);
    }

    [Fact]
    public void GetTitles_Series_HasNoRunningTime()
    {
        var series = TestTitles.Series(1, "TV-14", "Comedy");
        series.RunTimeTicks = TimeSpan.TicksPerHour; // of one episode
        SetMovies(series);

        var title = Assert.Single(_wheelLibrary.GetTitles(_user));

        Assert.Equal(BaseItemKind.Series, title.Kind);
        Assert.Null(title.Minutes);
    }

    [Fact]
    public void GetTitles_IncompleteItems_AreHandled()
    {
        var unnamed = TestTitles.LibraryItem(1);
        unnamed.Name = " ";
        var sparse = TestTitles.LibraryItem(2, null, " ", "Comedy");
        sparse.CustomRating = "Family";
        SetMovies(unnamed, sparse);

        var movie = Assert.Single(_wheelLibrary.GetTitles(_user));

        Assert.Equal(["Comedy"], movie.Genres);
        Assert.Equal("Family", movie.Rating);
        Assert.Null(movie.Year);
        Assert.Null(movie.Minutes);
        Assert.Null(movie.PosterTag);
    }

    [Fact]
    public void GetTitles_LongOverview_IsShortenedBetweenCharacters()
    {
        var item = TestTitles.LibraryItem(1);
        item.Overview = new string('a', 598) + string.Concat(Enumerable.Repeat("😀", 50));
        SetMovies(item);

        var overview = Assert.Single(_wheelLibrary.GetTitles(_user)).Overview;

        Assert.Equal(new string('a', 598) + "…", overview);
    }

    private void SetMovies(params BaseItem[] movies)
        => _libraryManager.Setup(manager => manager.GetItemList(It.IsAny<InternalItemsQuery>())).Returns(movies);
}
