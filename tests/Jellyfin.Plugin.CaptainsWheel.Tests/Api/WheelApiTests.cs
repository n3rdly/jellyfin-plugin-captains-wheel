using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Jellyfin.Data;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using Moq;
using Xunit;
using Match = System.Text.RegularExpressions.Match;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.Api;

[Trait("Category", "Integration")]
public sealed class WheelApiTests : IAsyncLifetime
{
    private const string Everyone = "/CaptainsWheel/Restrictions";

    // Links in the page, imports in scripts and URLs in styles
    private const string LinkedFilePattern = """(?:(?:href|src)="CaptainsWheel/|from '\./|url\("?)(?<file>[a-z0-9]+\.[a-z0-9]+)""";

    private TestServer _server = null!;

    private User Child => _server.Jellyfin.Child;

    private User Administrator => _server.Jellyfin.Administrator;

    private string OfChild => Everyone + "/" + Child.Id;

    public async ValueTask InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _server.Jellyfin.AddMovie(1, "PG", "Comedy");
        _server.Jellyfin.AddMovie(2, "PG", "Horror");
        _server.Jellyfin.AddMovie(3, "R", "Drama");
    }

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    [Theory]
    [InlineData("GET", "/CaptainsWheel/Titles")]
    [InlineData("GET", "/CaptainsWheel/Titles/00000000000000000000000000000001")]
    [InlineData("GET", "/CaptainsWheel/Settings")]
    [InlineData("GET", "/CaptainsWheel/Restrictions")]
    [InlineData("PUT", "/CaptainsWheel/Restrictions")]
    [InlineData("PUT", "/CaptainsWheel/HomeScreenTile")]
    public async Task TitlesAndSettings_WithoutSignIn_AreRefused(string method, string path)
    {
        using var response = await _server.SendAsync(new HttpMethod(method), path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Page_WithoutSignIn_IsServedWithSecurityHeaders()
    {
        using var response = await _server.SendAsync(HttpMethod.Get, "/CaptainsWheel");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        Assert.StartsWith("default-src 'none'", policy, StringComparison.Ordinal);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
    }

    // Links to files that are not served would only show up as a broken page.
    [Fact]
    public async Task Page_AllLinkedFiles_AreServed()
    {
        var pending = new Queue<string>(["/CaptainsWheel", "/CaptainsWheel/home.js", "/CaptainsWheel/home.css"]);
        var visited = new HashSet<string>();
        while (pending.TryDequeue(out var path))
        {
            if (!visited.Add(path))
            {
                continue;
            }

            using var response = await _server.SendAsync(HttpMethod.Get, path);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path} returned {response.StatusCode}");
            var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            foreach (Match match in Regex.Matches(content, LinkedFilePattern))
            {
                pending.Enqueue("/CaptainsWheel/" + match.Groups["file"].Value);
            }
        }

        Assert.Contains("/CaptainsWheel/filterform.js", visited);
        Assert.Contains("/CaptainsWheel/wheel.js", visited);
        Assert.Contains("/CaptainsWheel/font.woff2", visited);
        Assert.Contains("/CaptainsWheel/icon.svg", visited);
    }

    [Theory]
    [InlineData("/CaptainsWheel/missing.js")]
    [InlineData("/CaptainsWheel/..%2F..%2Fmeta.json")]
    [InlineData("/CaptainsWheel/cover.png")]
    [InlineData("/CaptainsWheel/settings.js")]
    public async Task Assets_FilesThatAreNotListed_AreNotServed(string path)
    {
        using var response = await _server.SendAsync(HttpMethod.Get, path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Titles_OfAChild_OnlyContainAllowedOnes()
    {
        await SaveAsync(Everyone, ["Horror"], []);
        await SaveAsync(OfChild, [], ["R"]);

        var titles = await GetJsonAsync("/CaptainsWheel/Titles", Child);
        using var blocked = await _server.SendAsync(HttpMethod.Get, $"/CaptainsWheel/Titles/{TestTitles.Id(2)}", Child);

        Assert.Equal(["Movie 1"], titles.EnumerateArray().Select(title => title.GetProperty("name").GetString()));
        Assert.Equal(HttpStatusCode.NotFound, blocked.StatusCode);
    }

    [Fact]
    public async Task Titles_ContainSeriesAndWhatWasWatched()
    {
        _server.Jellyfin.AddSeries(TestTitles.Series(4, "TV-14", "Comedy"), TestTitles.Episode(40, 1, 1));
        _server.Jellyfin.MarkAsWatched(1);
        await SaveAsync(OfChild, ["Horror"], []);

        var titles = (await GetJsonAsync("/CaptainsWheel/Titles", Child)).EnumerateArray().Select(title => (
            title.GetProperty("name").GetString(),
            title.GetProperty("kind").GetString(),
            title.GetProperty("isWatched").GetBoolean()));

        Assert.Equal([("Movie 1", "Movie", true), ("Movie 3", "Movie", false), ("Show 4", "Series", false)], titles);
    }

    // The page filters by these. A library without anything on the wheel must not be mentioned at all.
    [Fact]
    public async Task Titles_ContainTheirGenresAndLibraries()
    {
        _server.Jellyfin.AddLibrary("Movies", [1], [2, 3]);
        _server.Jellyfin.AddLibrary("Favorites", [3]);
        _server.Jellyfin.AddLibrary("Scary", [2]);
        _server.Jellyfin.AddLibrary("Empty");
        await SaveAsync(OfChild, ["Horror"], []);

        var response = await GetJsonAsync("/CaptainsWheel/Titles", Child);

        var titles = response.EnumerateArray().Select(title => string.Join(' ', ((string[])["genres", "libraries"])
            .SelectMany(name => title.GetProperty(name).EnumerateArray())
            .Select(name => name.GetString())));
        Assert.Equal(["Comedy Movies", "Drama Movies Favorites"], titles);
        _server.Jellyfin.RootFolder.Verify(folder => folder.GetChildren(Child, true, null), Times.Once); // only the ones the account can open
    }

    // The page waits for this before the wheel turns, so it must not take longer with a large library.
    [Fact]
    public async Task Title_DoesNotReadTheWholeLibrary()
    {
        await GetJsonAsync($"/CaptainsWheel/Titles/{TestTitles.Id(1)}", Child);

        _server.Jellyfin.LibraryManager.Verify(manager => manager.GetItemList(It.IsAny<InternalItemsQuery>()), Times.Never);
    }

    // What Jellyfin itself hides from an account: here by a tag, and by whatever else it checks, such as
    // the access to libraries.
    [Fact]
    public async Task Title_ThatJellyfinHidesFromTheAccount_IsNotServed()
    {
        _server.Jellyfin.LibraryManager.Object.GetItemById(TestTitles.Id(1))!.Tags = ["scary"];
        Child.SetPreference(PreferenceKind.BlockedTags, ["scary"]);
        var hidden = new Mock<Movie> { CallBase = true };
        hidden.Setup(movie => movie.GetClientTypeName()).Returns(nameof(Movie));
        hidden.Setup(movie => movie.IsVisibleStandalone(Child)).Returns(false);
        hidden.Setup(movie => movie.IsVisibleStandalone(Administrator)).Returns(true);
        hidden.Object.Name = "Hidden";
        _server.Jellyfin.LibraryManager.Setup(manager => manager.GetItemById(TestTitles.Id(6))).Returns(hidden.Object);

        foreach (var number in (int[])[1, 6])
        {
            var path = $"/CaptainsWheel/Titles/{TestTitles.Id(number)}";
            await ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, path, null, Child);
            await ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, path, null, Administrator);
        }
    }

    // Ids of anything else in Jellyfin, and of items that it only knows from metadata
    [Fact]
    public async Task Title_ThatCannotBeOnTheWheel_IsNotServed()
    {
        _server.Jellyfin.AddSeries(TestTitles.Series(4), TestTitles.Episode(40, 1, 1));
        _server.Jellyfin.LibraryManager.Object.GetItemById(TestTitles.Id(1))!.IsVirtualItem = true;
        _server.Jellyfin.LibraryManager.Object.GetItemById(TestTitles.Id(2))!.Name = " ";

        foreach (var number in (int[])[1, 2, 40, 99])
        {
            await ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/CaptainsWheel/Titles/{TestTitles.Id(number)}", null, Child);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(700)]
    public async Task Title_OfAMovie_HasThePositionToResumeFrom(long position)
    {
        _server.Jellyfin.SetPosition(_server.Jellyfin.LibraryManager.Object.GetItemById(TestTitles.Id(1))!, position);

        var movie = await GetJsonAsync($"/CaptainsWheel/Titles/{TestTitles.Id(1)}", Child);

        Assert.Equal(position, movie.GetProperty("positionTicks").GetInt64());
    }

    [Fact]
    public async Task Title_OfASeries_HasItsEpisodes()
    {
        _server.Jellyfin.AddSeries(TestTitles.Series(4), TestTitles.Episode(40, 1, 1));
        _server.Jellyfin.AddSeries(TestTitles.Series(5));

        var series = await GetJsonAsync($"/CaptainsWheel/Titles/{TestTitles.Id(4)}", Child);
        var movie = await GetJsonAsync($"/CaptainsWheel/Titles/{TestTitles.Id(1)}", Child);

        Assert.Equal(TestTitles.Id(40).ToString("N"), series.GetProperty("episodes").GetProperty("first").GetProperty("id").GetString());
        Assert.Equal(JsonValueKind.Null, series.GetProperty("episodes").GetProperty("next").ValueKind);
        Assert.Equal(JsonValueKind.Null, movie.GetProperty("episodes").ValueKind);

        // Nothing to play
        await ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/CaptainsWheel/Titles/{TestTitles.Id(5)}", null, Child);
    }

    // Blocked genres and ratings have to keep TV shows off the wheel as well.
    [Fact]
    public async Task Titles_BlockedSeries_IsNotServed()
    {
        _server.Jellyfin.AddSeries(TestTitles.Series(4, "TV-MA", "Comedy"), TestTitles.Episode(40, 1, 1));
        await SaveAsync(OfChild, [], ["TV-MA"]);

        Assert.DoesNotContain("Show 4", (await GetJsonAsync("/CaptainsWheel/Titles", Child)).GetRawText(), StringComparison.Ordinal);
        await ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"/CaptainsWheel/Titles/{TestTitles.Id(4)}", null, Child);
    }

    [Fact]
    public async Task Settings_AreRefusedToEveryoneButAdministrators()
    {
        await SaveAsync(OfChild, ["Horror"], []);

        var allowEverything = new { blockedGenres = Array.Empty<string>(), blockedRatings = Array.Empty<string>() };
        await ExpectAsync(HttpStatusCode.Forbidden, HttpMethod.Get, "/CaptainsWheel/Settings", null, Child);
        await ExpectAsync(HttpStatusCode.Forbidden, HttpMethod.Get, Everyone, null, Child);
        await ExpectAsync(HttpStatusCode.Forbidden, HttpMethod.Get, OfChild, null, Child);
        await ExpectAsync(HttpStatusCode.Forbidden, HttpMethod.Put, Everyone, allowEverything, Child);
        await ExpectAsync(HttpStatusCode.Forbidden, HttpMethod.Put, OfChild, allowEverything, Child);
        await ExpectAsync(HttpStatusCode.Forbidden, HttpMethod.Put, "/CaptainsWheel/HomeScreenTile", new { enabled = false }, Child);

        var genres = (await GetJsonAsync(OfChild, Administrator)).GetProperty("genres").EnumerateArray();
        Assert.Equal(["Horror"], genres.Where(genre => genre.GetProperty("isBlocked").GetBoolean()).Select(genre => genre.GetProperty("name").GetString()));
        Assert.True((await GetJsonAsync("/CaptainsWheel/Settings", Administrator)).GetProperty("isTileEnabled").GetBoolean());
    }

    [Fact]
    public async Task Settings_ListAllAccounts()
    {
        var settings = await GetJsonAsync("/CaptainsWheel/Settings", Administrator);

        var accounts = settings.GetProperty("accounts").EnumerateArray().Select(account => account.GetProperty("id").GetGuid());
        Assert.Equal([Child.Id, Administrator.Id], accounts); // by name
    }

    // An account's own setting has to survive while the same genre is blocked for everyone.
    [Fact]
    public async Task Restrictions_OfAnAccount_TellItsOwnFromTheOnesForEveryone()
    {
        await SaveAsync(Everyone, ["horror "], []);
        await SaveAsync(OfChild, ["Drama", "No longer used"], []);

        var restrictions = await GetJsonAsync(OfChild, Administrator);

        var genres = restrictions.GetProperty("genres").EnumerateArray().Select(genre => (
            genre.GetProperty("name").GetString(),
            genre.GetProperty("titleCount").GetInt32(),
            genre.GetProperty("isBlocked").GetBoolean(),
            genre.GetProperty("isBlockedForEveryone").GetBoolean()));
        Assert.Equal([("Comedy", 1, false, false), ("Drama", 1, true, false), ("Horror", 1, false, true), ("No longer used", 0, true, false)], genres);
        Assert.Equal(1, restrictions.GetProperty("wheelCount").GetInt32());
        Assert.Equal(3, restrictions.GetProperty("titleCount").GetInt32());
    }

    [Fact]
    public async Task Restrictions_InvalidRequests_AreRefused()
    {
        string[] none = [];
        object[] invalid =
        [
            new { },
            new { blockedGenres = none },
            new { blockedGenres = none, blockedRatings = (string[]?)null },
            new { blockedGenres = new string?[] { null }, blockedRatings = none },
            new { blockedGenres = none, blockedRatings = new[] { new string('x', 301) } },
            new { blockedGenres = Enumerable.Repeat("x", 1001), blockedRatings = none }
        ];
        foreach (var body in invalid)
        {
            await ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Put, Everyone, body, Administrator);
        }

        await ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Put, "/CaptainsWheel/HomeScreenTile", new { }, Administrator);
    }

    [Fact]
    public async Task Restrictions_AtTheLimits_AreSaved()
        => await SaveAsync(Everyone, [.. Enumerable.Repeat(new string('x', 100), 999), new string('y', 300)], [string.Empty]);

    // None of these may be mistaken for everyone.
    [Theory]
    [InlineData("5d1f7c0e-52a4-4c1c-8e43-0d6f4f1f4c11")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("not-an-id")]
    public async Task Restrictions_OfAnUnknownAccount_AreNotFound(string userId)
    {
        await ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"{Everyone}/{userId}", null, Administrator);
        await ExpectAsync(HttpStatusCode.NotFound, HttpMethod.Put, $"{Everyone}/{userId}", new { blockedGenres = new[] { "Horror" }, blockedRatings = Array.Empty<string>() }, Administrator);

        Assert.Equal(3, (await GetJsonAsync(Everyone, Administrator)).GetProperty("wheelCount").GetInt32());
    }

    private async Task<JsonElement> GetJsonAsync(string path, User user)
    {
        using var response = await _server.SendAsync(HttpMethod.Get, path, user);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return document.RootElement.Clone();
    }

    private Task SaveAsync(string path, string[] blockedGenres, string[] blockedRatings)
        => ExpectAsync(HttpStatusCode.OK, HttpMethod.Put, path, new { blockedGenres, blockedRatings }, Administrator);

    private async Task ExpectAsync(HttpStatusCode expected, HttpMethod method, string path, object? body, User user)
    {
        using var response = await _server.SendAsync(method, path, user, body);
        Assert.Equal(expected, response.StatusCode);
    }
}
