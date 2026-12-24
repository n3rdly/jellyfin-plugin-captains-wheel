using Jellyfin.Plugin.CaptainsWheel.HomeScreen;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.HomeScreen;

public sealed class TileStateStoreTests : IDisposable
{
    private const string FileName = "movie-wheel-tv.json";

    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _playlistId = Guid.NewGuid();
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void NewStore_IsEnabledWithoutPlaylists()
    {
        var store = CreateStore();

        Assert.True(store.IsEnabled);
        Assert.False(store.HasOutdatedPlaylists);
        Assert.Empty(store.PlaylistIds);
        Assert.Null(store.GetPlaylistId(_userId));
    }

    [Fact]
    public void Changes_AfterRestart_AreKept()
    {
        CreateStore().SetPlaylistId(_userId, _playlistId);
        Assert.Equal(_playlistId, CreateStore().GetPlaylistId(_userId));

        CreateStore().Reset(isEnabled: false);
        Assert.False(CreateStore().IsEnabled);
        Assert.Empty(CreateStore().PlaylistIds);
    }

    // Guards the names in the file: changing them would leave playlists behind.
    [Fact]
    public void Load_FileFromVersion133_HasOutdatedPlaylists()
    {
        File.WriteAllText(_folder.File(FileName), $$"""{"Enabled":false,"Playlists":{"{{_userId}}":"{{_playlistId}}"},"Layout":4}""");

        var store = CreateStore();

        Assert.False(store.IsEnabled);
        Assert.True(store.HasOutdatedPlaylists);
        Assert.Equal(_playlistId, store.GetPlaylistId(_userId));
    }

    [Fact]
    public void Load_DamagedFile_Throws()
    {
        File.WriteAllText(_folder.File(FileName), "{}");

        Assert.Throws<InvalidDataException>(() => CreateStore().IsEnabled);
    }

    private TileStateStore CreateStore() => new(_folder.ApplicationPaths);
}
