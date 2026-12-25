using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CaptainsWheel.Spins;

// The spin videos of one account: the one that can be played, and the one after it. Thread-safe. The files
// and the state only change together, under the same lock.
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

    public string Folder { get; }

    public string ShownVideoPath { get; }

    // Lets only one request at a time decide which spin to show.
    public SemaphoreSlim RequestLock { get; } = new(1, 1);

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

    public bool HasShownVideo => State.Shown is not null && File.Exists(ShownVideoPath);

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

    public void Update(Func<SpinShelfState, SpinShelfState> change)
    {
        lock (_lock)
        {
            Save(change(_state));
        }
    }

    public void AddNext(string videoPath, Spin spin)
    {
        lock (_lock)
        {
            File.Move(videoPath, _nextVideoPath, overwrite: true);
            Save(_state with { Next = spin });
        }
    }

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

    // A video that was started keeps its earlier time, unless playback has ended.
    public void SetWatchedAt(DateTimeOffset time, bool hasEnded)
    {
        lock (_lock)
        {
            _watchedAt = hasEnded ? time : _watchedAt ?? time;
        }
    }

    public bool IsWatched(DateTimeOffset now)
    {
        lock (_lock)
        {
            return _watchedAt <= now;
        }
    }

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
