using System.Text.Json.Serialization;
using Jellyfin.Plugin.CaptainsWheel.Titles;

namespace Jellyfin.Plugin.CaptainsWheel.ParentalControls;

/// <summary>
/// The genres and ratings that are kept off a wheel.
/// </summary>
/// <remarks>
/// An empty name stands for titles that have no genre, or no rating. The JSON names are part
/// of the saved file and of <see cref="ControlStore.GetFingerprint"/>, so they must not change.
/// </remarks>
/// <param name="BlockedGenres">The blocked genres.</param>
/// <param name="BlockedRatings">The blocked ratings.</param>
public sealed record Restrictions(
    [property: JsonPropertyName("Genres")] IReadOnlyList<string> BlockedGenres,
    [property: JsonPropertyName("Ratings")] IReadOnlyList<string> BlockedRatings)
{
    /// <summary>
    /// Gets restrictions that block nothing.
    /// </summary>
    public static Restrictions None { get; } = new([], []);

    /// <summary>
    /// Gets a value indicating whether nothing is blocked.
    /// </summary>
    public bool IsEmpty => BlockedGenres.Count == 0 && BlockedRatings.Count == 0;

    /// <summary>
    /// Gets the form of a genre or rating to compare it by, because libraries mix spellings
    /// such as "Horror", "horror" and "Horror ".
    /// </summary>
    /// <param name="name">The genre or rating.</param>
    /// <returns>The normalized name.</returns>
    public static string Normalize(string? name) => (name ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>
    /// Determines whether a list contains a genre or rating, regardless of spelling.
    /// </summary>
    /// <param name="names">The list.</param>
    /// <param name="name">The genre or rating.</param>
    /// <returns><c>true</c> if the list contains it.</returns>
    public static bool Contains(IReadOnlyList<string> names, string? name)
    {
        var normalized = Normalize(name);
        return names.Any(other => string.Equals(Normalize(other), normalized, StringComparison.Ordinal));
    }

    /// <summary>
    /// Determines whether a movie or TV show is off the wheel. A single blocked genre is enough,
    /// whatever its other genres are.
    /// </summary>
    /// <param name="title">The movie or TV show.</param>
    /// <returns><c>true</c> if it is blocked.</returns>
    public bool Blocks(WheelTitle title)
    {
        if (Contains(BlockedRatings, title.Rating))
        {
            return true;
        }

        return title.Genres.Count == 0
            ? Contains(BlockedGenres, string.Empty)
            : title.Genres.Any(genre => Contains(BlockedGenres, genre));
    }
}
