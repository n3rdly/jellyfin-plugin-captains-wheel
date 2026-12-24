namespace Jellyfin.Plugin.CaptainsWheel.Titles;

/// <summary>
/// Where an account can start watching a series.
/// </summary>
/// <param name="First">The first episode on the server.</param>
/// <param name="Next">
/// The episode to continue with, or <c>null</c> if the account has not started the series or has
/// nothing left to watch.
/// </param>
/// <param name="SeasonCount">How many seasons are on the server, without specials.</param>
public sealed record EpisodeChoices(WheelEpisode First, WheelEpisode? Next, int SeasonCount);
