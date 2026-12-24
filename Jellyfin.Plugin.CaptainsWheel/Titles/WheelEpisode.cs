namespace Jellyfin.Plugin.CaptainsWheel.Titles;

/// <summary>
/// An episode to start watching a series with.
/// </summary>
/// <param name="Id">The id of the episode in Jellyfin, without dashes.</param>
/// <param name="Name">The title.</param>
/// <param name="Season">The number of the season. Specials are in season 0.</param>
/// <param name="Number">The number in the season.</param>
/// <param name="PositionTicks">Where the account has stopped watching it, or 0.</param>
public sealed record WheelEpisode(string Id, string Name, int? Season, int? Number, long PositionTicks);
