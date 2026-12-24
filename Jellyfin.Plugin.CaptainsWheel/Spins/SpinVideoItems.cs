using System.Security.Cryptography;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CaptainsWheel.Spins;

/// <summary>
/// Manages the spin videos in Jellyfin's library, because clients can only play what is in there.
/// The items have no parent folder, so they do not show up when browsing.
/// </summary>
public sealed class SpinVideoItems
{
    /// <summary>
    /// The first half of the id of every spin video. The script and style that are added to
    /// Jellyfin's web client recognize the wheel by it.
    /// </summary>
    internal const string IdPrefix = "7b0c0c645b0e4a53";

    // Increase this to have existing items get the current name and images.
    private const int CurrentAppearanceVersion = 2;

    private readonly ILibraryManager _libraryManager;
    private readonly IUserDataManager _userDataManager;
    private readonly IMediaSourceManager _mediaSourceManager;
    private readonly ILogger<SpinVideoItems> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpinVideoItems"/> class.
    /// </summary>
    /// <param name="libraryManager">Instance of the <see cref="ILibraryManager"/> interface.</param>
    /// <param name="userDataManager">Instance of the <see cref="IUserDataManager"/> interface.</param>
    /// <param name="mediaSourceManager">Instance of the <see cref="IMediaSourceManager"/> interface.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{SpinVideoItems}"/> interface.</param>
    public SpinVideoItems(
        ILibraryManager libraryManager,
        IUserDataManager userDataManager,
        IMediaSourceManager mediaSourceManager,
        ILogger<SpinVideoItems> logger)
    {
        _libraryManager = libraryManager;
        _userDataManager = userDataManager;
        _mediaSourceManager = mediaSourceManager;
        _logger = logger;
    }

    /// <summary>
    /// Finds the item of a shelf.
    /// </summary>
    /// <param name="shelf">The shelf.</param>
    /// <returns>The item, or <c>null</c> if there is none.</returns>
    internal Video? Find(SpinShelf shelf)
        => shelf.State.VideoItemId is { } id ? _libraryManager.GetItemById(id) as Video : null;

    /// <summary>
    /// Gets the item of a shelf, creating or updating it as needed. The shelf must have a video.
    /// </summary>
    /// <param name="user">The account the shelf belongs to.</param>
    /// <param name="shelf">The shelf.</param>
    /// <returns>The item.</returns>
    internal async Task<Video> GetOrCreateAsync(User user, SpinShelf shelf)
    {
        var video = Find(shelf);
        if (video is not null && !HasCurrentId(video))
        {
            Delete(shelf);
            video = null;
        }

        if (video is null)
        {
            return await CreateAsync(user, shelf).ConfigureAwait(false);
        }

        await UpdateAppearanceAsync(video, shelf).ConfigureAwait(false);
        await UpdateVideoAsync(user, video, shelf).ConfigureAwait(false);
        return video;
    }

    /// <summary>
    /// Deletes the item of a shelf, but not its file.
    /// </summary>
    /// <param name="shelf">The shelf.</param>
    internal void Delete(SpinShelf shelf)
    {
        if (Find(shelf) is { } video)
        {
            _libraryManager.DeleteItem(video, new DeleteOptions { DeleteFileLocation = false }, false);
        }
    }

    // Version 1.2 used random ids.
    private static bool HasCurrentId(Video video)
        => video.Id.ToString("N").StartsWith(IdPrefix, StringComparison.Ordinal);

    // Jellyfin's own image provider picks up "cover" and "backdrop" files next to a video. With
    // other names, it would replace these images by a cover that an older version left there.
    private static async Task SetArtworkAsync(Video video, SpinShelf shelf)
    {
        await SetImageAsync(video, shelf, "cover.png", ImageType.Primary, 1280, 720).ConfigureAwait(false);
        await SetImageAsync(video, shelf, "backdrop.jpg", ImageType.Backdrop, 1920, 1080).ConfigureAwait(false);
        File.Delete(Path.Combine(shelf.Folder, "tile.png")); // the cover before version 1.3.4
    }

    private static async Task SetImageAsync(Video video, SpinShelf shelf, string fileName, ImageType type, int width, int height)
    {
        var path = Path.Combine(shelf.Folder, fileName);
        await EmbeddedResources.CopyToFileAsync("tv/" + fileName, path, CancellationToken.None).ConfigureAwait(false);
        var image = new ItemImageInfo
        {
            Path = path,
            Type = type,
            DateModified = File.GetLastWriteTimeUtc(path),
            Width = width,
            Height = height
        };
        video.SetImage(image, 0);
    }

    private static async Task UpdateAppearanceAsync(Video video, SpinShelf shelf)
    {
        if (shelf.State.AppearanceVersion == CurrentAppearanceVersion)
        {
            return;
        }

        video.Name = Plugin.DisplayName;
        await SetArtworkAsync(video, shelf).ConfigureAwait(false);
        await video.UpdateToRepositoryAsync(ItemUpdateType.ImageUpdate | ItemUpdateType.MetadataEdit, CancellationToken.None).ConfigureAwait(false);
        shelf.Update(state => state with { AppearanceVersion = CurrentAppearanceVersion });
    }

    private async Task UpdateVideoAsync(User user, Video video, SpinShelf shelf)
    {
        // Clients cache by this date, so it has to follow the file. The database may not keep its
        // full precision.
        var dateModified = File.GetLastWriteTimeUtc(shelf.ShownVideoPath);
        if ((video.DateModified - dateModified).Duration() < TimeSpan.FromSeconds(1))
        {
            return;
        }

        video.DateModified = dateModified;
        await video.UpdateToRepositoryAsync(ItemUpdateType.MetadataEdit, CancellationToken.None).ConfigureAwait(false);
        MarkUnplayed(user, video);
    }

    private async Task<Video> CreateAsync(User user, SpinShelf shelf)
    {
        var video = new Video
        {
            Id = Guid.Parse(IdPrefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8))),
            Name = Plugin.DisplayName,
            Overview = "Can't decide? Press Play. The wheel spins, and the movie it lands on starts.",
            Path = shelf.ShownVideoPath,
            Container = "mp4",
            RunTimeTicks = TimeSpan.FromSeconds(SpinMotion.TotalSeconds).Ticks,
            OfficialRating = "G", // Jellyfin can hide unrated items from children
            DateCreated = DateTime.UtcNow,
            DateModified = File.GetLastWriteTimeUtc(shelf.ShownVideoPath)
        };
        await SetArtworkAsync(video, shelf).ConfigureAwait(false);
        _libraryManager.CreateItem(video, null);
        shelf.Update(state => state with { VideoItemId = video.Id, AppearanceVersion = CurrentAppearanceVersion });
        await ProbeAsync(user, video).ConfigureAwait(false);
        return video;
    }

    // Otherwise Jellyfin probes the file when it is first played, which delays the start.
    private async Task ProbeAsync(User user, Video video)
    {
        try
        {
            await _mediaSourceManager.GetPlaybackMediaSources(video, user, true, false, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not probe the Captain's Wheel video of {User}. Jellyfin tries again on playback", user.Username);
        }
    }

    // Some clients start a playlist at its first unplayed item, which has to be the spin.
    private void MarkUnplayed(User user, Video video)
    {
        if (_userDataManager.GetUserData(user, video) is { } data && (data.Played || data.PlaybackPositionTicks > 0))
        {
            data.Played = false;
            data.PlaybackPositionTicks = 0;
            _userDataManager.SaveUserData(user, video, data, UserDataSaveReason.TogglePlayed, CancellationToken.None);
        }
    }
}
