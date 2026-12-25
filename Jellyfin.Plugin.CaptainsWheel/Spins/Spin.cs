using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.CaptainsWheel.Spins;

// The JSON names are part of the saved file, so they must not change.
//
// The fingerprint is of the parental controls the video was made under. Other titles go past in it, so it's
// not only the winner that has to be allowed.
internal sealed record Spin(
    [property: JsonPropertyName("Pick")] Guid MovieId,
    [property: JsonPropertyName("Rules")] string ControlsFingerprint);
