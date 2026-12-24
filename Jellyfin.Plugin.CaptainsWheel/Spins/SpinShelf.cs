using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CaptainsWheel.Spins;

/// <summary>
/// The spin videos of one account: the one that can be played and the one after it.
/// </summary>
/// <remarks>
/// All members are thread-safe. The files and the state that describes them only change together,
/// while holding the same lock.
/// </remarks>
internal sealed class SpinShelf : IDisposable
{
    private readonly string _statePath;
    private readonly string _nextVideoPath;
    private readonly Lock _lock = new();
    private SpinShelfState _state;
    private DateTimeOffset? _watchedAt;

    private SpinShelf(string folder, string statePath, SpinShelfState state)
    {
        Folder = folder;
        ShownVideoPath = Path.Combine(folder, "spin.mp4");
        _nextVideoPath = Path.Combine(folder, "next.mp4");
        _statePath = statePath;
        _state = state;
    }

    /// <summary>
    /// Gets the folder that holds the files.
    /// </summary>
    public string Folder { get; }

    /// <summary>
    /// Gets the path of the video that can be played.
    /// </summary>
    public string ShownVideoPath { get; }

    /// <summary>
    /// Gets the lock that lets only one request at a time decide which spin to show.
    /// </summary>
    public SemaphoreSlim RequestLock { get; } = new(1, 1);

    /// <summary>
    /// Gets the current state.
    /// </summary>
    public SpinShelfState State
    {
        get
        {
            lock (_lock)
            {
                return _state;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether there is a video that can be played.
    /// </summary>
    public bool HasShownVideo => State.Shown is not null && File.Exists(ShownVideoPath);

    /// <summary>
    /// Loads the shelf from its folder, which does not have to exist yet.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="logger">The logger.</param>
    /// <returns>The shelf.</returns>
    public static SpinShelf Load(string folder, ILogger logger)
    {
        var statePath = Path.Combine(folder, "spins.json");
        var state = SpinShelfState.Empty;
        try
        {
            if (File.Exists(statePath))
            {
                state = JsonSerializer.Deserialize<SpinShelfState>(File.ReadAllText(statePath)) ?? state;
            }
        }
        catch (JsonException ex)
        {
            // Unlike with parental controls it is safe to start over: the videos are made again.
            logger.LogWarning(ex, "{Path} is damaged. Making new Captain's Wheel spins", statePath);
        }

        return new SpinShelf(folder, statePath, state);
    }

    /// <summary>
    /// Changes and saves the state. The folder must exist.
    /// </summary>
    /// <param name="change">Returns the new state for the current one.</param>
    public void Update(Func<SpinShelfState, SpinShelfState> change)
    {
        lock (_lock)
        {
            Save(change(_state));
        }
    }

    /// <summary>
    /// Adds a finished video as the next one.
    /// </summary>
    /// <param name="videoPath">The path of the video, which is moved.</param>
    /// <param name="spin">The spin it shows.</param>
    public void AddNext(string videoPath, Spin spin)
    {
        lock (_lock)
        {
            File.Move(videoPath, _nextVideoPath, overwrite: true);
            Save(_state with { Next = spin });
        }
    }

    /// <summary>
    /// Replaces the video that can be played by the next one.
    /// </summary>
    /// <param name="policy">The policy that has to allow it.</param>
    /// <returns><c>true</c> if it was replaced, or <c>false</c> if there is no next one that is allowed.</returns>
    public bool TryAdvance(SpinPolicy policy)
    {
        lock (_lock)
        {
            if (!policy.Allows(_state.Next) || !File.Exists(_nextVideoPath))
            {
                return false;
            }

            File.Move(_nextVideoPath, ShownVideoPath, overwrite: true);
            Save(_state with { Shown = _state.Next, Next = null });
            _watchedAt = null;
            return true;
        }
    }

    /// <summary>
    /// Removes the video that can be played.
    /// </summary>
    public void RemoveShown()
    {
        lock (_lock)
        {
            if (_state.Shown is not null)
            {
                File.Delete(ShownVideoPath);
                Save(_state with { Shown = null });
            }
        }
    }

    /// <summary>
    /// Sets when the video counts as watched. A video that was started keeps its earlier time.
    /// </summary>
    /// <param name="time">The time.</param>
    /// <param name="hasEnded">Whether playback has ended, which overrules any earlier time.</param>
    public void SetWatchedAt(DateTimeOffset time, bool hasEnded)
    {
        lock (_lock)
        {
            _watchedAt = hasEnded ? time : _watchedAt ?? time;
        }
    }

    /// <summary>
    /// Determines whether the video has been watched.
    /// </summary>
    /// <param name="now">The current time.</param>
    /// <returns><c>true</c> if it has.</returns>
    public bool IsWatched(DateTimeOffset now)
    {
        lock (_lock)
        {
            return _watchedAt <= now;
        }
    }

    /// <summary>
    /// Deletes the folder and everything in it.
    /// </summary>
    public void Clear()
    {
        lock (_lock)
        {
            Directory.Delete(Folder, recursive: true);
            _state = SpinShelfState.Empty;
        }
    }

    /// <inheritdoc />
    public void Dispose() => RequestLock.Dispose();

    private void Save(SpinShelfState state)
    {
        JsonFile.Write(_statePath, state);
        _state = state;
    }
}
