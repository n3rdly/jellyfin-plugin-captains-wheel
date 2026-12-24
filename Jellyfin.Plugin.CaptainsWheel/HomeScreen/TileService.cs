using System.Security.Cryptography;
using Jellyfin.Data;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.CaptainsWheel.Spins;
using Jellyfin.Plugin.CaptainsWheel.Titles;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Playlists;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Playlists;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CaptainsWheel.HomeScreen;

/// <summary>
/// Manages what the home screen tiles open: the spin video itself or, for clients that cannot play
/// it as a multi-part movie, a private playlist with the video and the winning movie.
/// </summary>
public sealed class TileService : IDisposable
{
    // Clients request a playlist several times while opening it. All of those have to get the
    // same movie, or the one that plays is not the one that was shown.
    private static readonly TimeSpan _repeatedRequestWindow = TimeSpan.FromSeconds(5);

    private readonly IUserManager _userManager;
    private readonly ILibraryManager _libraryManager;
    private readonly IPlaylistManager _playlistManager;
    private readonly IProviderManager _providerManager;
    private readonly WheelLibrary _wheelLibrary;
    private readonly SpinStore _spinStore;
    private readonly TileStateStore _stateStore;
    private readonly ILogger<TileService> _logger;

    // Serializes everything that creates or deletes playlists.
    private readonly SemaphoreSlim _playlistLock = new(1, 1);
    private readonly Lock _fallbackLock = new();
    private readonly Dictionary<Guid, DateTime> _lastFallbackPicks = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="TileService"/> class.
    /// </summary>
    /// <param name="userManager">Instance of the <see cref="IUserManager"/> interface.</param>
    /// <param name="libraryManager">Instance of the <see cref="ILibraryManager"/> interface.</param>
    /// <param name="playlistManager">Instance of the <see cref="IPlaylistManager"/> interface.</param>
    /// <param name="providerManager">Instance of the <see cref="IProviderManager"/> interface.</param>
    /// <param name="wheelLibrary">Instance of the <see cref="WheelLibrary"/> class.</param>
    /// <param name="spinStore">Instance of the <see cref="SpinStore"/> class.</param>
    /// <param name="stateStore">Instance of the <see cref="TileStateStore"/> class.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{TileService}"/> interface.</param>
    public TileService(
        IUserManager userManager,
        ILibraryManager libraryManager,
        IPlaylistManager playlistManager,
        IProviderManager providerManager,
        WheelLibrary wheelLibrary,
        SpinStore spinStore,
        TileStateStore stateStore,
        ILogger<TileService> logger)
    {
        _userManager = userManager;
        _libraryManager = libraryManager;
        _playlistManager = playlistManager;
        _providerManager = providerManager;
        _wheelLibrary = wheelLibrary;
        _spinStore = spinStore;
        _stateStore = stateStore;
        _logger = logger;
    }

    /// <summary>
    /// Gets a value indicating whether accounts get a tile.
    /// </summary>
    public bool IsEnabled => _stateStore.IsEnabled;

    /// <inheritdoc />
    public void Dispose() => _playlistLock.Dispose();

    /// <summary>
    /// Turns the tile on or off for all accounts. Turning it off deletes all spin videos and
    /// playlists.
    /// </summary>
    /// <param name="isEnabled">Whether accounts get a tile.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the change. New videos are made in the background after it.</returns>
    public async Task SetEnabledAsync(bool isEnabled, CancellationToken cancellationToken)
    {
        await _playlistLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (isEnabled == _stateStore.IsEnabled)
            {
                return;
            }

            if (isEnabled)
            {
                _spinStore.Resume();
            }
            else
            {
                DeletePlaylists();
                await _spinStore.StopAndClearAsync().ConfigureAwait(false);
            }

            _stateStore.Reset(isEnabled);
        }
        finally
        {
            _playlistLock.Release();
        }

        if (isEnabled)
        {
            PrepareInBackground(null);
        }
    }

    /// <summary>
    /// Makes sure that accounts have a spin to show, and the one after it in reserve.
    /// </summary>
    /// <param name="userId">The account, or <c>null</c> for all accounts.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the preparation.</returns>
    public async Task PrepareAsync(Guid? userId, CancellationToken cancellationToken)
    {
        await DeleteOutdatedPlaylistsAsync(cancellationToken).ConfigureAwait(false);

        var users = _userManager.GetUsers()
            .Where(user => (userId is null || user.Id == userId) && !user.HasPermission(PermissionKind.IsDisabled))
            .ToList();
        foreach (var user in users)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_stateStore.IsEnabled)
            {
                return;
            }

            await _spinStore.PrepareAsync(user, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Runs <see cref="PrepareAsync"/> in the background.
    /// </summary>
    /// <param name="userId">The account, or <c>null</c> for all accounts.</param>
    public void PrepareInBackground(Guid? userId)
        => _ = Task.Run(async () =>
        {
            try
            {
                await PrepareAsync(userId, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // Nothing awaits this task. The scheduled task tries again within the hour.
                _logger.LogError(ex, "Error preparing Captain's Wheel spins");
            }
        });

    /// <summary>
    /// Gets the id of an account's playlist.
    /// </summary>
    /// <param name="userId">The account.</param>
    /// <returns>The id, or <c>null</c> if none was created.</returns>
    public Guid? GetPlaylistId(Guid userId) => _stateStore.GetPlaylistId(userId);

    /// <summary>
    /// Gets the playlist of an account. It is only created once a client needs it, because all
    /// other clients would list it among the account's own playlists.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <returns>The playlist, or <c>null</c> if the account deleted it.</returns>
    public async Task<Playlist?> GetOrCreatePlaylistAsync(User user)
    {
        if (_stateStore.GetPlaylistId(user.Id) is { } existingId)
        {
            return _libraryManager.GetItemById(existingId) as Playlist;
        }

        await _playlistLock.WaitAsync().ConfigureAwait(false);
        try
        {
            // Another request may have created it while this one was waiting.
            return _stateStore.GetPlaylistId(user.Id) is { } createdId
                ? _libraryManager.GetItemById(createdId) as Playlist
                : await CreatePlaylistAsync(user).ConfigureAwait(false);
        }
        finally
        {
            _playlistLock.Release();
        }
    }

    /// <summary>
    /// Updates the content of a playlist: the spin video and its winning movie or, if there is no
    /// video, only a movie.
    /// </summary>
    /// <param name="user">The owner of the playlist.</param>
    /// <param name="playlist">The playlist.</param>
    /// <param name="isOpening">
    /// Whether someone is opening the playlist and expects a new spin. Otherwise a valid spin is
    /// kept, because the client has already shown it.
    /// </param>
    /// <returns>A task representing the update.</returns>
    public async Task UpdatePlaylistAsync(User user, Playlist playlist, bool isOpening)
    {
        var spin = await _spinStore.GetCurrentAsync(user, isOpening).ConfigureAwait(false);
        Guid[] itemIds = spin is null ? PickWithoutSpin(user, playlist, isOpening) : [spin.Video.Id, spin.MovieId];
        if (playlist.LinkedChildren.Select(child => child.ItemId ?? Guid.Empty).SequenceEqual(itemIds))
        {
            return;
        }

        playlist.LinkedChildren = itemIds
            .Select(id => _libraryManager.GetItemById(id))
            .OfType<BaseItem>()
            .Select(LinkedChild.Create)
            .ToArray();
        await playlist.UpdateToRepositoryAsync(ItemUpdateType.MetadataEdit, CancellationToken.None).ConfigureAwait(false);
    }

    // Used if no video can be made, for example because ffmpeg is missing.
    private Guid[] PickWithoutSpin(User user, Playlist playlist, bool isOpening)
    {
        lock (_fallbackLock)
        {
            var movieIds = _wheelLibrary.GetCaptainsWheel(user).Select(movie => Guid.Parse(movie.Id)).ToList();
            var currentId = playlist.LinkedChildren is [{ ItemId: { } onlyId }] ? onlyId : Guid.Empty;
            var now = DateTime.UtcNow;
            var wantsNewPick = isOpening && now - _lastFallbackPicks.GetValueOrDefault(user.Id) > _repeatedRequestWindow;
            if (movieIds.Contains(currentId) && !wantsNewPick)
            {
                return [currentId];
            }

            _lastFallbackPicks[user.Id] = now;
            if (movieIds.Count > 1)
            {
                movieIds.Remove(currentId); // the same movie again would look like nothing happened
            }

            return movieIds.Count == 0 ? [] : [movieIds[RandomNumberGenerator.GetInt32(movieIds.Count)]];
        }
    }

    private async Task<Playlist?> CreatePlaylistAsync(User user)
    {
        var result = await _playlistManager.CreatePlaylist(new PlaylistCreationRequest
        {
            Name = Plugin.DisplayName,
            UserId = user.Id,
            MediaType = MediaType.Video,
            Public = false
        }).ConfigureAwait(false);

        // Saved before anything below can fail, or the next request would create another one.
        var playlistId = Guid.Parse(result.Id);
        _stateStore.SetPlaylistId(user.Id, playlistId);
        if (_libraryManager.GetItemById(playlistId) is not Playlist playlist)
        {
            _logger.LogError("Captain's Wheel playlist {PlaylistId} is missing right after it was created", playlistId);
            return null;
        }

        await UpdatePlaylistAsync(user, playlist, isOpening: false).ConfigureAwait(false);
        var cover = EmbeddedResources.Open("tv/cover.png");
        await using (cover.ConfigureAwait(false))
        {
            await _providerManager.SaveImage(playlist, cover, "image/png", ImageType.Primary, null, CancellationToken.None).ConfigureAwait(false);
        }

        await playlist.UpdateToRepositoryAsync(ItemUpdateType.ImageUpdate, CancellationToken.None).ConfigureAwait(false);
        return playlist;
    }

    private async Task DeleteOutdatedPlaylistsAsync(CancellationToken cancellationToken)
    {
        await _playlistLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_stateStore.HasOutdatedPlaylists)
            {
                DeletePlaylists();
                _stateStore.Reset(_stateStore.IsEnabled);
            }
        }
        finally
        {
            _playlistLock.Release();
        }
    }

    private void DeletePlaylists()
    {
        foreach (var playlist in _stateStore.PlaylistIds.Select(id => _libraryManager.GetItemById(id)).OfType<Playlist>())
        {
            _libraryManager.DeleteItem(playlist, new DeleteOptions { DeleteFileLocation = true }, true);
        }
    }
}
