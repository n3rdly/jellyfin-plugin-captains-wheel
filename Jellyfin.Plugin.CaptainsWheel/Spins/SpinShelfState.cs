using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.CaptainsWheel.Spins;

/// <summary>
/// The saved state of a <see cref="SpinShelf"/>.
/// </summary>
/// <remarks>The JSON names are part of the saved file, so they must not change.</remarks>
/// <param name="Shown">The spin that can be played.</param>
/// <param name="Next">The spin that replaces it once it has been watched.</param>
/// <param name="VideoItemId">The id of the video in Jellyfin's library.</param>
/// <param name="AppearanceVersion">The version of the name and images of that video, or 0 if it predates versions.</param>
internal sealed record SpinShelfState(
    [property: JsonPropertyName("Shown")] Spin? Shown,
    [property: JsonPropertyName("Next")] Spin? Next,
    [property: JsonPropertyName("Item")] Guid? VideoItemId,
    [property: JsonPropertyName("Art")] int AppearanceVersion = 0)
{
    /// <summary>
    /// Gets the state of a new shelf.
    /// </summary>
    public static SpinShelfState Empty { get; } = new(null, null, null);
}
