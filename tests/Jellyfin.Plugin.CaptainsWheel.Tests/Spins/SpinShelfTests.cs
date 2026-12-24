using Jellyfin.Plugin.CaptainsWheel.Spins;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.Spins;

public sealed class SpinShelfTests : IDisposable
{
    private const string Fingerprint = "fingerprint";

    private readonly TemporaryFolder _folder = new();
    private readonly SpinPolicy _policy = new(Fingerprint, [TestTitles.WheelTitle(1), TestTitles.WheelTitle(2)]);
    private readonly SpinShelf _shelf;

    public SpinShelfTests()
    {
        _shelf = Load();
    }

    public void Dispose()
    {
        _shelf.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public void TryAdvance_AllowedNextSpin_ReplacesVideoAndSurvivesRestart()
    {
        Assert.False(_shelf.TryAdvance(_policy));

        AddNext(1);
        Assert.False(_shelf.HasShownVideo);
        Assert.True(_shelf.TryAdvance(_policy));

        Assert.True(_shelf.HasShownVideo);
        Assert.Equal("video 1", File.ReadAllText(_shelf.ShownVideoPath));
        Assert.Null(_shelf.State.Next);
        using var reloaded = Load();
        Assert.Equal(TestTitles.Id(1), reloaded.State.Shown?.MovieId);
    }

    [Fact]
    public void TryAdvance_BlockedNextSpin_KeepsShownVideo()
    {
        AddNext(1);
        _shelf.TryAdvance(_policy);
        AddNext(3);

        Assert.False(_shelf.TryAdvance(_policy));

        Assert.Equal(TestTitles.Id(1), _shelf.State.Shown?.MovieId);
        Assert.Equal("video 1", File.ReadAllText(_shelf.ShownVideoPath));
    }

    [Fact]
    public void RemoveShown_DeletesTheVideo()
    {
        AddNext(1);
        _shelf.TryAdvance(_policy);

        _shelf.RemoveShown();

        Assert.False(File.Exists(_shelf.ShownVideoPath));
        Assert.Null(_shelf.State.Shown);
    }

    // The background job and requests change different parts of the state at the same time.
    [Fact]
    public async Task Update_ConcurrentChanges_AreAllKept()
    {
        var updates = Enumerable.Range(0, 200).Select(_ => Task.Run(
            () => _shelf.Update(state => state with { AppearanceVersion = state.AppearanceVersion + 1 })));
        var additions = Enumerable.Range(0, 20).Select(i => Task.Run(
            () => _shelf.Update(state => state with { Next = new Spin(TestTitles.Id(i), Fingerprint) })));

        await Task.WhenAll(updates.Concat(additions));

        Assert.Equal(200, _shelf.State.AppearanceVersion);
        Assert.NotNull(_shelf.State.Next);
    }

    [Fact]
    public void IsWatched_FollowsPlayback()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.False(_shelf.IsWatched(now));

        _shelf.SetWatchedAt(now.AddMinutes(1), hasEnded: false);
        _shelf.SetWatchedAt(now.AddMinutes(5), hasEnded: false);
        Assert.False(_shelf.IsWatched(now));
        Assert.True(_shelf.IsWatched(now.AddMinutes(1)));

        _shelf.SetWatchedAt(now, hasEnded: true);
        Assert.True(_shelf.IsWatched(now));

        AddNext(1);
        _shelf.TryAdvance(_policy);
        Assert.False(_shelf.IsWatched(now.AddMinutes(10)));
    }

    [Fact]
    public void Load_DamagedState_StartsOverAndLogsIt()
    {
        File.WriteAllText(_folder.File("spins.json"), "not json");
        var logger = new Mock<ILogger>();

        using var shelf = SpinShelf.Load(_folder.Path, logger.Object);

        Assert.Equal(SpinShelfState.Empty, shelf.State);
        Assert.Contains(logger.Invocations, invocation => invocation.Arguments[0] is LogLevel.Warning);
    }

    // Guards the names in the file: changing them would orphan the videos in Jellyfin's library.
    [Fact]
    public void Load_StateFromVersion133_IsRead()
    {
        File.WriteAllText(
            _folder.File("spins.json"),
            $$"""{"Shown":{"Pick":"{{TestTitles.Id(1)}}","Rules":"fingerprint"},"Next":null,"Item":"{{TestTitles.Id(2)}}"}""");

        using var shelf = Load();

        Assert.Equal(new SpinShelfState(new Spin(TestTitles.Id(1), Fingerprint), null, TestTitles.Id(2)), shelf.State);
    }

    private SpinShelf Load() => SpinShelf.Load(_folder.Path, NullLogger.Instance);

    private void AddNext(int movie)
    {
        var path = _folder.File("rendered.mp4");
        File.WriteAllText(path, $"video {movie}");
        _shelf.AddNext(path, new Spin(TestTitles.Id(movie), Fingerprint));
    }
}
