using System.Security.Cryptography;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.CaptainsWheel.ParentalControls;
using Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;
using Jellyfin.Plugin.CaptainsWheel.Titles;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CaptainsWheel.Spins;

/// <summary>
/// Picks movies and makes the spin videos of them, in the background.
/// </summary>
public sealed class SpinProducer : IDisposable
{
    private static readonly TimeSpan _shutdownTimeout = TimeSpan.FromSeconds(5);

    private readonly ILibraryManager _libraryManager;
    private readonly IMediaEncoder _mediaEncoder;
    private readonly WheelLibrary _wheelLibrary;
    private readonly ControlStore _controlStore;
    private readonly ILogger<SpinProducer> _logger;

    // One at a time, because rendering takes a whole processor core.
    private readonly SemaphoreSlim _renderSlot = new(1, 1);
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, Job> _jobs = [];
    private volatile bool _isStopped;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpinProducer"/> class.
    /// </summary>
    /// <param name="libraryManager">Instance of the <see cref="ILibraryManager"/> interface.</param>
    /// <param name="mediaEncoder">Instance of the <see cref="IMediaEncoder"/> interface.</param>
    /// <param name="wheelLibrary">Instance of the <see cref="WheelLibrary"/> class.</param>
    /// <param name="controlStore">Instance of the <see cref="ControlStore"/> class.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{SpinProducer}"/> interface.</param>
    public SpinProducer(
        ILibraryManager libraryManager,
        IMediaEncoder mediaEncoder,
        WheelLibrary wheelLibrary,
        ControlStore controlStore,
        ILogger<SpinProducer> logger)
    {
        _libraryManager = libraryManager;
        _mediaEncoder = mediaEncoder;
        _wheelLibrary = wheelLibrary;
        _controlStore = controlStore;
        _logger = logger;
    }

    /// <summary>
    /// Gets a value indicating whether no spins are made, because the tiles are turned off or
    /// Jellyfin is shutting down.
    /// </summary>
    internal bool IsStopped => _isStopped;

    /// <summary>
    /// Stops all rendering, so that no ffmpeg process outlives Jellyfin.
    /// </summary>
    public void Dispose()
    {
        if (Task.WhenAll(StopJobs()).Wait(_shutdownTimeout))
        {
            _renderSlot.Dispose(); // still needed by a job that did not stop in time
        }
    }

    /// <summary>
    /// Makes sure that a shelf has a next spin. Does nothing if it has one that is allowed, or if
    /// one is already being made.
    /// </summary>
    /// <param name="user">The account the shelf belongs to.</param>
    /// <param name="shelf">The shelf.</param>
    /// <param name="excludedMovieId">A movie that should not win, if there are others.</param>
    /// <returns>A task that completes when the video is ready or could not be made. It never fails.</returns>
    internal Task EnsureNextAsync(User user, SpinShelf shelf, Guid? excludedMovieId = null)
    {
        lock (_lock)
        {
            if (_isStopped)
            {
                return Task.CompletedTask;
            }

            var fingerprint = _controlStore.GetFingerprint(user.Id);
            if (_jobs.TryGetValue(user.Id, out var job) && !job.Task.IsCompleted)
            {
                if (string.Equals(job.ControlsFingerprint, fingerprint, StringComparison.Ordinal))
                {
                    return job.Task;
                }

                // The parental controls have changed, so its video could not be shown.
                _ = job.Cancellation.CancelAsync();
            }

            var cancellation = new CancellationTokenSource();
            var task = Task.Run(() => ProduceAsync(user, shelf, excludedMovieId, cancellation.Token), CancellationToken.None);
            _jobs[user.Id] = new Job(task, fingerprint, cancellation);
            return task;
        }
    }

    /// <summary>
    /// Stops making spins until <see cref="Resume"/> is called.
    /// </summary>
    /// <returns>A task that completes when no more files are written.</returns>
    internal async Task StopAsync()
    {
        await Task.WhenAll(StopJobs()).ConfigureAwait(false);
    }

    /// <summary>
    /// Allows spins to be made again.
    /// </summary>
    internal void Resume() => _isStopped = false;

    // Every movie has the same chance, except that none should win twice in a row.
    private static WheelTitle PickWinner(IReadOnlyList<WheelTitle> wheel, Guid? excludedMovieId, Guid? shownMovieId)
    {
        var candidates = wheel
            .Where(movie => Guid.Parse(movie.Id) is var id && id != excludedMovieId && id != shownMovieId)
            .ToList();
        var choices = candidates.Count > 0 ? candidates : wheel;
        return choices[RandomNumberGenerator.GetInt32(choices.Count)];
    }

    private Task[] StopJobs()
    {
        lock (_lock)
        {
            _isStopped = true;
            foreach (var job in _jobs.Values)
            {
                _ = job.Cancellation.CancelAsync();
            }

            return _jobs.Values.Select(job => job.Task).ToArray();
        }
    }

    private async Task ProduceAsync(User user, SpinShelf shelf, Guid? excludedMovieId, CancellationToken cancellationToken)
    {
        try
        {
            await _renderSlot.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (!_isStopped)
                {
                    await ProduceNextAsync(user, shelf, excludedMovieId, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                _renderSlot.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug("Canceled a Captain's Wheel video for {User}", user.Username);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error making a Captain's Wheel video for {User}", user.Username);
        }
    }

    private async Task ProduceNextAsync(User user, SpinShelf shelf, Guid? excludedMovieId, CancellationToken cancellationToken)
    {
        // Read here and not when the job was queued, because it may have waited for a while.
        var fingerprint = _controlStore.GetFingerprint(user.Id);
        var wheel = _wheelLibrary.GetCaptainsWheel(user);
        var acceptable = wheel.Count > 1 ? wheel.Where(movie => Guid.Parse(movie.Id) != excludedMovieId) : wheel;
        if (wheel.Count == 0 || new SpinPolicy(fingerprint, acceptable).Allows(shelf.State.Next))
        {
            return;
        }

        var winner = PickWinner(wheel, excludedMovieId, shelf.State.Shown?.MovieId);
        Directory.CreateDirectory(shelf.Folder);
        var outputPath = Path.Combine(shelf.Folder, "making.mp4");
        await RenderAsync(winner, wheel, outputPath, cancellationToken).ConfigureAwait(false);
        shelf.AddNext(outputPath, new Spin(Guid.Parse(winner.Id), fingerprint));
    }

    private async Task RenderAsync(WheelTitle winner, IReadOnlyList<WheelTitle> wheel, string outputPath, CancellationToken cancellationToken)
    {
        var ffmpegPath = _mediaEncoder.EncoderPath;
        if (string.IsNullOrEmpty(ffmpegPath))
        {
            throw new InvalidOperationException("Jellyfin has not found ffmpeg, which is needed to make Captain's Wheel videos.");
        }

        var posterPath = GetPosterPath(winner);
        try
        {
            await SpinVideoRenderer.RenderAsync(ffmpegPath, outputPath, winner, wheel, posterPath, cancellationToken).ConfigureAwait(false);
        }
        catch (FfmpegException ex) when (posterPath is not null)
        {
            _logger.LogWarning(ex, "Making the Captain's Wheel video again without the poster {Path}, which may be the cause", posterPath);
            await SpinVideoRenderer.RenderAsync(ffmpegPath, outputPath, winner, wheel, null, cancellationToken).ConfigureAwait(false);
        }
    }

    private string? GetPosterPath(WheelTitle movie)
    {
        var poster = _libraryManager.GetItemById(Guid.Parse(movie.Id))?.GetImageInfo(ImageType.Primary, 0);
        return poster is { IsLocalFile: true } && File.Exists(poster.Path) ? poster.Path : null;
    }

    private sealed record Job(Task Task, string ControlsFingerprint, CancellationTokenSource Cancellation);
}
