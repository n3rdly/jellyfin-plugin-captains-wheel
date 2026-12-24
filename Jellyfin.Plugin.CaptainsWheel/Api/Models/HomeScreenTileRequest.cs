using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.CaptainsWheel.Api.Models;

/// <summary>
/// A request to turn the home screen tile on or off.
/// </summary>
public sealed class HomeScreenTileRequest
{
    /// <summary>
    /// Gets or sets a value indicating whether accounts get a tile.
    /// </summary>
    [JsonPropertyName("enabled")]
    [JsonRequired]
    public bool Enabled { get; set; }
}
