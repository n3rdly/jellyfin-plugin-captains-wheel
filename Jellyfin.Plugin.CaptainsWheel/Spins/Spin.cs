using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.CaptainsWheel.Spins;

/// <summary>
/// A spin of the wheel that a video was made of.
/// </summary>
/// <remarks>The JSON names are part of the saved file, so they must not change.</remarks>
/// <param name="MovieId">The id of the winning movie.</param>
/// <param name="ControlsFingerprint">
/// The <see cref="ParentalControls.ControlStore.GetFingerprint">fingerprint</see> of the parental
/// controls the video was made under. Other titles go past in it, so it is not only the winner
/// that has to be allowed.
/// </param>
internal sealed record Spin(
    [property: JsonPropertyName("Pick")] Guid MovieId,
    [property: JsonPropertyName("Rules")] string ControlsFingerprint);
