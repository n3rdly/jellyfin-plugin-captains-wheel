using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;

namespace Jellyfin.Plugin.CaptainsWheel.Titles;

internal static class UserDataManagerExtensions
{
    public static long GetPositionTicks(this IUserDataManager userDataManager, User user, BaseItem item)
        => userDataManager.GetUserData(user, item)?.PlaybackPositionTicks ?? 0;
}
