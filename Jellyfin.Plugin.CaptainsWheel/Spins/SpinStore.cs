using System.Collections.Concurrent;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.CaptainsWheel.ParentalControls;
using Jellyfin.Plugin.CaptainsWheel.Titles;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Session;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CaptainsWheel.Spins;

/// <summary>
/// Decides which spin each account can play.
/// </summary>
/// <remarks>
/// Each account has a spin that can be played and another one in reserve. Once the first has been
/// watched, the reserve takes its place and a new one is made. A spin is discarded as soon as the
/// <see cref="SpinPolicy"/> no longer allows it.
/// </remarks>
public sealed class SpinStore : IDisposable
{
    // How long a request may wait for a video that is still being made.
    private static readonly TimeSpan _maxRequestDelay = TimeSpan.FromSeconds(15);

    // Not every client reports the end of playback, so a started video counts as watched after this.
    private static readonly TimeSpan _maxWatchDuration = TimeSpan.FromMinutes(1);

    private readonly ISessionManager _sessionManager;
    private readonly WheelLibrary _wheelLibrary;
    private readonly ControlStore _controlStore;
    private readonly SpinProducer _producer;
    private readonly SpinVideoItems _videoItems;
    private readonly ILogger<SpinStore> _logger;
    private readonly string _rootFolder;
    private readonly ConcurrentDictionary<Guid, Lazy<SpinShelf>> _shelves = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="SpinStore"/> class.
    /// </summary>
    /// <param name="applicationPaths">Instance of the <see cref="IApplicationPaths"/> interface.</param>
    /// <param name="sessionManager">Instance of the <see cref="ISessionManager"/> interface.</param>
    /// <param name="wheelLibrary">Instance of the <see cref="WheelLibrary"/> class.</param>
    /// <param name="controlStore">Instance of the <see cref="ControlStore"/> class.</param>
    /// <param name="producer">Instance of the <see cref="SpinProducer"/> class.</param>
    /// <param name="videoItems">Instance of the <see cref="SpinVideoItems"/> class.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{SpinStore}"/> interface.</param>
    public SpinStore(
        IApplicationPaths applicationPaths,
        ISessionManager sessionManager,
        WheelLibrary wheelLibrary,
        ControlStore controlStore,
        SpinProducer producer,
        SpinVideoItems videoItems,
        ILogger<SpinStore> logger)
    {
        // The plugin was called Movie Wheel before version 1.6. Jellyfin's database has these paths.
        _rootFolder = Path.Combine(applicationPaths.DataPath, "movie-wheel");
        _sessionManager = sessionManager;
        _wheelLibrary = wheelLibrary;
        _controlStore = controlStore;
        _producer = producer;
        _videoItems = videoItems;
        _logger = logger;

        _sessionManager.PlaybackStart += OnPlaybackStart;
        _sessionManager.PlaybackStopped += OnPlaybackStopped;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _sessionManager.PlaybackStart -= OnPlaybackStart;
        _sessionManager.PlaybackStopped -= OnPlaybackStopped;
        foreach (var shelf in _shelves.Values.Where(shelf => shelf.IsValueCreated))
        {
            shelf.Value.Dispose();
        }
    }

    /// <summary>
    /// Finds the video an account can play, without changing anything.
    /// </summary>
    /// <param name="userId">The account.</param>
    /// <returns>The video, or <c>null</c> if there is none yet.</returns>
    public Video? FindVideo(Guid userId)
    {
        var shelf = GetShelf(userId);
        return shelf.HasShownVideo ? _videoItems.Find(shelf) : null;
    }

    /// <summary>
    /// Determines whether an item in Jellyfin's library is an account's spin video.
    /// </summary>
    /// <param name="userId">The account.</param>
    /// <param name="itemId">The id of the item.</param>
    /// <returns><c>true</c> if it is.</returns>
    public bool IsSpinVideo(Guid userId, Guid itemId) => GetShelf(userId).State.VideoItemId == itemId;

    /// <summary>
    /// Records that an account starts watching its video.
    /// </summary>
    /// <param name="userId">The account.</param>
    public void MarkStarted(Guid userId)
        => GetShelf(userId).SetWatchedAt(DateTimeOffset.UtcNow + _maxWatchDuration, hasEnded: false);

    /// <summary>
    /// Gets the spin an account can play. One that is no longer allowed is replaced.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <param name="isOpening">
    /// Whether someone is opening the wheel. Then a spin that has been watched is replaced as well,
    /// and the request may wait for a new one to be made.
    /// </param>
    /// <returns>The spin, or <c>null</c> if there is none.</returns>
    public async Task<CurrentSpin?> GetCurrentAsync(User user, bool isOpening)
    {
        var shelf = GetShelf(user.Id);
        await shelf.RequestLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!await EnsureShownAsync(user, shelf, isOpening).ConfigureAwait(false))
            {
                return null;
            }

            var video = await _videoItems.GetOrCreateAsync(user, shelf).ConfigureAwait(false);
            return shelf.State.Shown is { } spin && video.IsVisible(user) ? new CurrentSpin(spin.MovieId, video) : null;
        }
        catch (Exception ex)
        {
            // Callers can do without a video, so this must not fail their whole request.
            _logger.LogError(ex, "Error getting the Captain's Wheel spin of {User}", user.Username);
            return null;
        }
        finally
        {
            shelf.RequestLock.Release();
        }
    }

    /// <summary>
    /// Makes sure that an account has a spin to play, and another one in reserve.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the preparation.</returns>
    public async Task PrepareAsync(User user, CancellationToken cancellationToken)
    {
        if (_producer.IsStopped)
        {
            return;
        }

        var shelf = GetShelf(user.Id);
        if (await GetCurrentAsync(user, isOpening: false).ConfigureAwait(false) is null)
        {
            await _producer.EnsureNextAsync(user, shelf).WaitAsync(cancellationToken).ConfigureAwait(false);
            if (_producer.IsStopped)
            {
                return; // this may be because Jellyfin is shutting down and its services are gone
            }

            await GetCurrentAsync(user, isOpening: false).ConfigureAwait(false);
        }

        await _producer.EnsureNextAsync(user, shelf).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes all spins of all accounts, and makes no new ones until <see cref="Resume"/> is called.
    /// </summary>
    /// <returns>A task representing the deletion.</returns>
    public async Task StopAndClearAsync()
    {
        await _producer.StopAsync().ConfigureAwait(false);
        if (!Directory.Exists(_rootFolder))
        {
            return;
        }

        foreach (var folder in Directory.GetDirectories(_rootFolder))
        {
            if (Guid.TryParse(Path.GetFileName(folder), out var userId))
            {
                var shelf = GetShelf(userId);
                _videoItems.Delete(shelf);
                shelf.Clear();
            }
        }
    }

    /// <summary>
    /// Allows spins to be made again.
    /// </summary>
    public void Resume() => _producer.Resume();

    // Lazy, because the dictionary can otherwise load a shelf twice and drop one of them.
    private SpinShelf GetShelf(Guid userId)
        => _shelves.GetOrAdd(
            userId,
            id => new Lazy<SpinShelf>(() => SpinShelf.Load(Path.Combine(_rootFolder, id.ToString("N")), _logger))).Value;

    private SpinPolicy GetPolicy(User user) => new(_controlStore.GetFingerprint(user.Id), _wheelLibrary.GetCaptainsWheel(user));

    // Returns whether there is a spin that may be shown.
    private async Task<bool> EnsureShownAsync(User user, SpinShelf shelf, bool isOpening)
    {
        var policy = GetPolicy(user);
        var isAllowed = shelf.HasShownVideo && policy.Allows(shelf.State.Shown);
        var isWatched = isOpening && shelf.IsWatched(DateTimeOffset.UtcNow);
        if (isAllowed && !isWatched)
        {
            return true;
        }

        if (isOpening && policy.HasMovies)
        {
            policy = await WaitForNextAsync(user, shelf, policy).ConfigureAwait(false);
        }

        if (shelf.TryAdvance(policy))
        {
            _ = _producer.EnsureNextAsync(user, shelf, excludedMovieId: shelf.State.Shown?.MovieId);
            return true;
        }

        if (isAllowed)
        {
            return true; // better to show a watched spin again than nothing
        }

        shelf.RemoveShown();
        return false;
    }

    // Returns the policy after waiting, because the parental controls can change in the meantime.
    private async Task<SpinPolicy> WaitForNextAsync(User user, SpinShelf shelf, SpinPolicy policy)
    {
        // Two attempts, because a job that is already running can turn out to be for a movie or
        // for parental controls that are no longer right.
        const int MaxAttempts = 2;

        var timeout = Task.Delay(_maxRequestDelay);
        for (var attempt = 0; attempt < MaxAttempts && !timeout.IsCompleted && !policy.Allows(shelf.State.Next); attempt++)
        {
            await Task.WhenAny(_producer.EnsureNextAsync(user, shelf), timeout).ConfigureAwait(false);
            policy = GetPolicy(user);
        }

        return policy;
    }

    private void OnPlaybackStart(object? sender, PlaybackProgressEventArgs e)
        => RecordPlayback(e, DateTimeOffset.UtcNow + _maxWatchDuration, hasEnded: false);

    private void OnPlaybackStopped(object? sender, PlaybackStopEventArgs e)
        => RecordPlayback(e, DateTimeOffset.UtcNow, hasEnded: true);

    // Runs for everything that is played on the server.
    private void RecordPlayback(PlaybackProgressEventArgs e, DateTimeOffset watchedAt, bool hasEnded)
    {
        if (e.Item is not Video video || e.Users is null)
        {
            return;
        }

        foreach (var user in e.Users)
        {
            // Whoever plays a spin video has requested it before, so its shelf is loaded. Not
            // loading any others keeps unrelated playback free of file access.
            if (_shelves.TryGetValue(user.Id, out var shelf) && shelf.Value.State.VideoItemId == video.Id)
            {
                shelf.Value.SetWatchedAt(watchedAt, hasEnded);
            }
        }
    }
}
