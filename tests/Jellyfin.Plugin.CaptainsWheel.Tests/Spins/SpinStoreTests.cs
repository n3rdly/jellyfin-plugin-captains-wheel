using System.Text.Json.Nodes;
using System.Diagnostics;
using System.Globalization;
using Jellyfin.Plugin.CaptainsWheel.ParentalControls;
using Jellyfin.Plugin.CaptainsWheel.Spins;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.Spins;

[Trait("Category", "Integration")]
public sealed class SpinStoreTests : IDisposable
{
    private readonly JellyfinMocks _jellyfin = new();
    private readonly ServiceProvider _services;
    private readonly SpinStore _spinStore;
    private readonly ControlStore _controlStore;

    public SpinStoreTests()
    {
        _jellyfin.AddMovie(1, "PG", "Comedy");
        _jellyfin.AddMovie(2, "PG", "Horror");
        _jellyfin.AddMovie(3, "PG", "Comedy", "Horror");

        _services = CreateServices();
        _spinStore = _services.GetRequiredService<SpinStore>();
        _controlStore = _services.GetRequiredService<ControlStore>();
    }

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _services.Dispose();
        _jellyfin.Dispose();
    }

    [Fact]
    public async Task GetCurrentAsync_UntilItIsWatched_ReturnsTheSameSpin()
    {
        _jellyfin.UseFakeFfmpeg();
        await _spinStore.PrepareAsync(_jellyfin.Child, CancellationToken);

        var first = await _spinStore.GetCurrentAsync(_jellyfin.Child, isOpening: true);
        Assert.NotNull(first);
        Assert.True(_spinStore.IsSpinVideo(_jellyfin.Child.Id, first.Video.Id));
        Assert.False(_spinStore.IsSpinVideo(_jellyfin.Administrator.Id, first.Video.Id));
        Assert.Equal(first, await _spinStore.GetCurrentAsync(_jellyfin.Child, isOpening: true));

        // The client still shows this one, so it stays until the wheel is opened again.
        FinishPlayback(first);
        Assert.Equal(first, await _spinStore.GetCurrentAsync(_jellyfin.Child, isOpening: false));

        var second = await _spinStore.GetCurrentAsync(_jellyfin.Child, isOpening: true);
        Assert.NotNull(second);
        Assert.NotEqual(first.MovieId, second.MovieId);
        Assert.Equal(first.Video.Id, second.Video.Id);
    }

    // Existing items stay in Jellyfin's database, with the name the plugin had when it made them.
    [Fact]
    public async Task GetCurrentAsync_ItemFromVersion15_GetsTheNewName()
    {
        _jellyfin.UseFakeFfmpeg();
        await _spinStore.PrepareAsync(_jellyfin.Child, CancellationToken);
        var video = (await _spinStore.GetCurrentAsync(_jellyfin.Child, isOpening: true))!.Video;
        video.Name = "Movie Wheel";
        var statePath = Assert.Single(Directory.GetFiles(_jellyfin.Folder.Path, "spins.json", SearchOption.AllDirectories));
        var state = JsonNode.Parse(await File.ReadAllTextAsync(statePath, CancellationToken))!;
        state["Art"] = 1;
        await File.WriteAllTextAsync(statePath, state.ToJsonString(), CancellationToken);

        await using var restarted = CreateServices();
        var current = await restarted.GetRequiredService<SpinStore>().GetCurrentAsync(_jellyfin.Child, isOpening: true);

        Assert.Equal(video.Id, current!.Video.Id);
        Assert.Equal("Captain's Wheel", current.Video.Name);
    }

    [Fact]
    public async Task GetCurrentAsync_AfterControlsChanged_OnlyReturnsAllowedMovies()
    {
        _jellyfin.UseFakeFfmpeg();
        await _spinStore.PrepareAsync(_jellyfin.Child, CancellationToken);

        _controlStore.SetRestrictions(_jellyfin.Child.Id, new Restrictions(["Horror"], []));

        Assert.Null(await _spinStore.GetCurrentAsync(_jellyfin.Child, isOpening: false));
        Assert.Null(_spinStore.FindVideo(_jellyfin.Child.Id));
        var spin = await _spinStore.GetCurrentAsync(_jellyfin.Child, isOpening: true);
        Assert.Equal(TestTitles.Id(1), spin?.MovieId);
    }

    [Fact]
    public async Task GetCurrentAsync_EverythingBlocked_ReturnsNull()
    {
        _jellyfin.UseFakeFfmpeg();
        await _spinStore.PrepareAsync(_jellyfin.Child, CancellationToken);

        _controlStore.SetEveryone(new Restrictions([], ["PG"]));

        Assert.Null(await _spinStore.GetCurrentAsync(_jellyfin.Child, isOpening: true));
    }

    [Fact]
    public async Task GetCurrentAsync_BrokenFfmpeg_ReturnsNull()
    {
        _jellyfin.UseFakeFfmpeg("cat > /dev/null; echo broken >&2; exit 1");

        await _spinStore.PrepareAsync(_jellyfin.Child, CancellationToken);

        Assert.Null(await _spinStore.GetCurrentAsync(_jellyfin.Child, isOpening: true));
    }

    [Fact]
    public async Task StopAndClearAsync_RemovesEverythingUntilResumed()
    {
        _jellyfin.UseFakeFfmpeg();
        await _spinStore.PrepareAsync(_jellyfin.Child, CancellationToken);
        var spin = await _spinStore.GetCurrentAsync(_jellyfin.Child, isOpening: false);
        Assert.NotNull(spin);

        await _spinStore.StopAndClearAsync();
        await _spinStore.PrepareAsync(_jellyfin.Child, CancellationToken);

        Assert.Empty(Directory.GetDirectories(_jellyfin.Folder.File("movie-wheel")));
        Assert.Null(_jellyfin.LibraryManager.Object.GetItemById(spin.Video.Id));

        _spinStore.Resume();
        await _spinStore.PrepareAsync(_jellyfin.Child, CancellationToken);
        Assert.NotNull(_spinStore.FindVideo(_jellyfin.Child.Id));
    }

    [Fact]
    public async Task Dispose_WhileRendering_StopsFfmpeg()
    {
        var processIdPath = _jellyfin.Folder.File("process-id");
        _jellyfin.UseFakeFfmpeg($"echo $$ > {processIdPath}.new; mv {processIdPath}.new {processIdPath}; exec sleep 60");
        var preparation = _spinStore.PrepareAsync(_jellyfin.Child, CancellationToken);
        while (!File.Exists(processIdPath))
        {
            await Task.Delay(20, CancellationToken);
        }

        await _services.DisposeAsync();

        var processId = int.Parse(await File.ReadAllTextAsync(processIdPath, CancellationToken), CultureInfo.InvariantCulture);
        Assert.Throws<ArgumentException>(() => Process.GetProcessById(processId));
        await preparation;
        Assert.Empty(Directory.GetFiles(_jellyfin.Folder.Path, "*.ass", SearchOption.AllDirectories));
    }

    private void FinishPlayback(CurrentSpin spin)
        => _jellyfin.SessionManager.Raise(
            manager => manager.PlaybackStopped += null,
            new PlaybackStopEventArgs { Item = spin.Video, Users = [_jellyfin.Child] });

    private ServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        _jellyfin.Register(services);
        return services.BuildServiceProvider();
    }
}
