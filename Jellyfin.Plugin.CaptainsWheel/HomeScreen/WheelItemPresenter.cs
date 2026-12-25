using Jellyfin.Data.Enums;
using MediaBrowser.Model.Dto;

namespace Jellyfin.Plugin.CaptainsWheel.HomeScreen;

internal static class WheelItemPresenter
{
    // Clients then request the second part, the winning movie, and play it right after the first.
    public static void PresentAsMultiPartMovie(BaseItemDto item)
    {
        item.Type = BaseItemKind.Movie;
        item.PartCount = 2;
        item.PrimaryImageAspectRatio = 16 / 9.0;
        item.OfficialRating = null;
        item.CanDelete = false;
        item.CanDownload = false;

        // Every spin is new, so clients must not offer to resume it or mark it as watched.
        if (item.UserData is { } userData)
        {
            userData.Played = false;
            userData.PlaybackPositionTicks = 0;
            userData.PlayedPercentage = null;
        }
    }

    // Clients show the winner before the wheel has spun, so nothing may give it away. The id stays, or the
    // movie couldn't be played.
    public static void HideIdentity(BaseItemDto item)
    {
        item.Name = "The wheel's pick";
        item.OriginalTitle = null;
        item.SortName = null;
        item.ForcedSortName = null;
        item.Overview = null;
        item.Path = null;
        item.OfficialRating = null;
        item.ProductionYear = null;
        item.PremiereDate = null;
        item.CommunityRating = null;
        item.CriticRating = null;
        item.ImageTags = [];
        item.BackdropImageTags = [];
        item.ImageBlurHashes = null;
        item.Taglines = null;
        item.Genres = null;
        item.GenreItems = null;
        item.Tags = null;
        item.People = null;
        item.Studios = null;
        item.ProviderIds = null;
        item.ExternalUrls = null;
        item.RemoteTrailers = null;
    }
}
