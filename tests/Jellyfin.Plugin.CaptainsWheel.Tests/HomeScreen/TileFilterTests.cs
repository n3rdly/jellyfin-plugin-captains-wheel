using System.Text.Json;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.CaptainsWheel.HomeScreen;
using Jellyfin.Plugin.CaptainsWheel.Spins;
using Jellyfin.Plugin.CaptainsWheel.Tests.Api;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Playlists;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.HomeScreen;

[Trait("Category", "Integration")]
public sealed class TileFilterTests : IAsyncLifetime
{
    private TestServer _server = null!;

    private User Child => _server.Jellyfin.Child;

    public async ValueTask InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _server.Jellyfin.UseFakeFfmpeg();
        _server.Jellyfin.AddMovie(1, "PG", "Comedy");
        _server.Jellyfin.AddMovie(2, "PG", "Comedy");
        await _server.Services.GetRequiredService<TileService>().PrepareAsync(null, TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    [Fact]
    public async Task UserViews_KnownClient_GetTheTileAfterTheLibraries()
    {
        var views = await GetItemsAsync("/UserViews", "Jellyfin Web");

        Assert.Equal(["Movies", "Captain's Wheel"], views.Select(view => view.GetProperty("Name").GetString()));
        Assert.Equal(2, views[1].GetProperty("PartCount").GetInt32());
    }

    [Fact]
    public async Task UserViews_UnknownClientOrOtherAccount_AreNotChanged()
    {
        Assert.Single(await GetItemsAsync("/UserViews", "Finamp"));
        Assert.Single(await GetItemsAsync($"/UserViews?userId={_server.Jellyfin.Administrator.Id}", "Jellyfin Web"));

        // Only clients that need a playlist may cause one to be created in the account.
        _server.Jellyfin.PlaylistManager.Verify(manager => manager.CreatePlaylist(It.IsAny<PlaylistCreationRequest>()), Times.Never);
    }

    [Fact]
    public async Task UserViews_TileTurnedOff_AreNotChanged()
    {
        await _server.Services.GetRequiredService<TileService>().SetEnabledAsync(false, TestContext.Current.CancellationToken);

        Assert.Single(await GetItemsAsync("/UserViews", "Jellyfin Web"));
    }

    // The plugin must never break Jellyfin's own responses.
    [Fact]
    public async Task UserViews_PluginFails_AreNotChanged()
    {
        _server.Jellyfin.DtoService
            .Setup(service => service.GetBaseItemDto(It.IsAny<BaseItem>(), It.IsAny<DtoOptions>(), It.IsAny<User>(), It.IsAny<BaseItem>()))
            .Throws<InvalidOperationException>();

        Assert.Single(await GetItemsAsync("/UserViews", "Jellyfin Web"));
    }

    [Fact]
    public async Task AdditionalPart_OfTheSpinVideo_IsTheHiddenWinner()
    {
        var spin = await _server.Services.GetRequiredService<SpinStore>().GetCurrentAsync(Child, isOpening: false);
        Assert.NotNull(spin);

        var part = Assert.Single(await GetItemsAsync($"/Videos/{spin.Video.Id}/AdditionalParts", "Jellyfin Android TV"));

        Assert.Equal(spin.MovieId, part.GetProperty("Id").GetGuid());
        Assert.Equal("The wheel's pick", part.GetProperty("Name").GetString());
        Assert.Empty(await GetItemsAsync($"/Videos/{TestTitles.Id(1)}/AdditionalParts", "Jellyfin Android TV"));
    }

    private async Task<List<JsonElement>> GetItemsAsync(string path, string client)
    {
        using var response = await _server.SendAsync(HttpMethod.Get, path, Child, client: client);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return document.RootElement.GetProperty("Items").Clone().EnumerateArray().ToList();
    }
}
