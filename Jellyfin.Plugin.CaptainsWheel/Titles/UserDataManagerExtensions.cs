using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;

namespace Jellyfin.Plugin.CaptainsWheel.Titles;

/// <summary>
/// Extensions for <see cref="IUserDataManager"/>.
/// </summary>
internal static class UserDataManagerExtensions
{
    /// <summary>
    /// Gets where an account has stopped watching an item.
    /// </summary>
    /// <param name="userDataManager">The user data manager.</param>
    /// <param name="user">The account.</param>
    /// <param name="item">The movie or episode.</param>
    /// <returns>The position in ticks, or 0 to start at the beginning.</returns>
    public static long GetPositionTicks(this IUserDataManager userDataManager, User user, BaseItem item)
        => userDataManager.GetUserData(user, item)?.PlaybackPositionTicks ?? 0;
}
