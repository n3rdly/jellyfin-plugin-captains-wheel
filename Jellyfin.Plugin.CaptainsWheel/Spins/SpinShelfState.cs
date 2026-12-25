using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.CaptainsWheel.Spins;

// The JSON names are part of the saved file, so they must not change. AppearanceVersion is 0 for videos from
// before there were versions.
internal sealed record SpinShelfState(
    [property: JsonPropertyName("Shown")] Spin? Shown,
    [property: JsonPropertyName("Next")] Spin? Next,
    [property: JsonPropertyName("Item")] Guid? VideoItemId,
    [property: JsonPropertyName("Art")] int AppearanceVersion = 0)
{
    public static SpinShelfState Empty { get; } = new(null, null, null);
}
