using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.CaptainsWheel.Spins;

/// <summary>
/// The spin an account can play now.
/// </summary>
/// <param name="MovieId">The id of the winning movie.</param>
/// <param name="Video">The video of the wheel landing on that movie.</param>
public sealed record CurrentSpin(Guid MovieId, Video Video);
