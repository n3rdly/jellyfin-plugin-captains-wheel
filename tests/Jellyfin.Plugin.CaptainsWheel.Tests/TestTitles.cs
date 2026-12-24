using Jellyfin.Data.Enums;
using Jellyfin.Plugin.CaptainsWheel.Titles;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;

namespace Jellyfin.Plugin.CaptainsWheel.Tests;

internal static class TestTitles
{
    public static Guid Id(int number) => new($"{number:x32}");

    public static WheelTitle WheelTitle(int number, string? rating = null, params string[] genres)
        => new(Id(number).ToString("N"), BaseItemKind.Movie, $"Movie {number}", 2000, 90, rating, genres, null, null);

    public static BaseItem LibraryItem(int number, string? rating = null, params string[] genres)
        => new Movie
        {
            Id = Id(number),
            Name = $"Movie {number}",
            OfficialRating = rating,
            Genres = genres
        };

    public static Series Series(int number, string? rating = null, params string[] genres)
        => new()
        {
            Id = Id(number),
            Name = $"Show {number}",
            OfficialRating = rating,
            Genres = genres,
            PresentationUniqueKey = $"show {number}"
        };

    public static Episode Episode(int number, int? season, int? episode)
        => new() { Id = Id(number), Name = $"Episode {number}", ParentIndexNumber = season, IndexNumber = episode };
}
