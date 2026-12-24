using Jellyfin.Data.Enums;

namespace Jellyfin.Plugin.CaptainsWheel.Titles;

/// <summary>
/// A movie or TV show on the wheel. This is sent to the page as it is, so it must not hold
/// anything the account should not see, such as file paths.
/// </summary>
/// <param name="Id">The id of the item in Jellyfin, without dashes.</param>
/// <param name="Kind">Whether it is a movie or a series.</param>
/// <param name="Name">The title.</param>
/// <param name="Year">The production year.</param>
/// <param name="Minutes">The running time of a movie in minutes.</param>
/// <param name="Rating">The age rating.</param>
/// <param name="Genres">The genres.</param>
/// <param name="Overview">The description, shortened if it is long.</param>
/// <param name="PosterTag">A value that changes when the poster does, or <c>null</c> without a poster.</param>
public sealed record WheelTitle(
    string Id,
    BaseItemKind Kind,
    string Name,
    int? Year,
    int? Minutes,
    string? Rating,
    IReadOnlyList<string> Genres,
    string? Overview,
    string? PosterTag);
