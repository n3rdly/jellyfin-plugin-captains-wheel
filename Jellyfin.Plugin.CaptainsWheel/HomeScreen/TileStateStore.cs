using System.Text.Json;
using System.Text.Json.Serialization;
using MediaBrowser.Common.Configuration;

namespace Jellyfin.Plugin.CaptainsWheel.HomeScreen;

/// <summary>
/// Stores whether the home screen tile is enabled, and which playlists were created for clients
/// that need one.
/// </summary>
public sealed class TileStateStore
{
    // Increase this to have existing playlists created again, for example with a new name or cover.
    private const int CurrentPlaylistVersion = 6;

    private readonly string _path;
    private readonly Lock _lock = new();
    private TileState? _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="TileStateStore"/> class.
    /// </summary>
    /// <param name="applicationPaths">Instance of the <see cref="IApplicationPaths"/> interface.</param>
    public TileStateStore(IApplicationPaths applicationPaths)
    {
        // The plugin was called Movie Wheel before version 1.6. With another file name it would turn the
        // tile back on for everybody, and leave the old playlists behind.
        _path = Path.Combine(applicationPaths.PluginConfigurationsPath, "movie-wheel-tv.json");
    }

    /// <summary>
    /// Gets a value indicating whether accounts get a tile.
    /// </summary>
    public bool IsEnabled => Load().IsEnabled;

    /// <summary>
    /// Gets a value indicating whether the playlists were created by an older version.
    /// </summary>
    public bool HasOutdatedPlaylists => Load().PlaylistVersion < CurrentPlaylistVersion;

    /// <summary>
    /// Gets the ids of all playlists.
    /// </summary>
    public IReadOnlyCollection<Guid> PlaylistIds => Load().PlaylistIds.Values;

    /// <summary>
    /// Gets the playlist of an account.
    /// </summary>
    /// <param name="userId">The account.</param>
    /// <returns>The id of the playlist, or <c>null</c> if none was created.</returns>
    public Guid? GetPlaylistId(Guid userId) => Load().PlaylistIds.TryGetValue(userId, out var id) ? id : null;

    /// <summary>
    /// Sets the playlist of an account.
    /// </summary>
    /// <param name="userId">The account.</param>
    /// <param name="playlistId">The id of the playlist.</param>
    public void SetPlaylistId(Guid userId, Guid playlistId)
    {
        lock (_lock)
        {
            var state = Load();
            Save(state with { PlaylistIds = new Dictionary<Guid, Guid>(state.PlaylistIds) { [userId] = playlistId } });
        }
    }

    /// <summary>
    /// Forgets all playlists.
    /// </summary>
    /// <param name="isEnabled">Whether accounts get a tile from now on.</param>
    public void Reset(bool isEnabled)
    {
        lock (_lock)
        {
            Save(new TileState(isEnabled, [], CurrentPlaylistVersion));
        }
    }

    private TileState Load()
    {
        lock (_lock)
        {
            if (_state is not null)
            {
                return _state;
            }

            if (!File.Exists(_path))
            {
                return _state = new TileState(true, [], CurrentPlaylistVersion);
            }

            // Starting over would leave playlists behind that the plugin no longer knows about.
            return _state = JsonSerializer.Deserialize<TileState>(File.ReadAllText(_path)) is { PlaylistIds: not null } state
                ? state
                : throw new InvalidDataException(_path + " is damaged. Delete it, and any leftover Captain's Wheel playlists, to start over.");
        }
    }

    private void Save(TileState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        JsonFile.Write(_path, state);
        _state = state;
    }

    // The JSON names are part of the saved file, so they must not change.
    private sealed record TileState(
        [property: JsonPropertyName("Enabled")] bool IsEnabled,
        [property: JsonPropertyName("Playlists")] Dictionary<Guid, Guid> PlaylistIds,
        [property: JsonPropertyName("Layout")] int PlaylistVersion);
}
