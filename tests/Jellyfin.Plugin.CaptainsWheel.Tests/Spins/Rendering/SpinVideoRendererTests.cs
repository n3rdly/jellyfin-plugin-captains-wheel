using System.Diagnostics;
using Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.Spins.Rendering;

/// <summary>
/// Smoke tests with a real ffmpeg. They are skipped if there is none with libass, like the one that
/// comes with Jellyfin.
/// </summary>
[Trait("Category", "Smoke")]
public sealed class SpinVideoRendererTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task RenderAsync_MakesAPlayableVideoAndCleansUp()
    {
        await SkipWithoutFfmpegAsync();
        var outputPath = _folder.File("spin.mp4");
        var wheel = Enumerable.Range(1, 30).Select(number => TestTitles.WheelTitle(number)).ToList();

        await SpinVideoRenderer.RenderAsync("ffmpeg", outputPath, wheel[0], wheel, null, TestContext.Current.CancellationToken);

        // Decodes the whole video. Any error makes ffmpeg fail.
        await FfmpegProcess.RunAsync(
            "ffmpeg",
            ["-v", "error", "-xerror", "-i", outputPath, "-f", "null", "-"],
            _folder.Path,
            (_, _) => Task.CompletedTask,
            TestContext.Current.CancellationToken);
        Assert.Equal([outputPath], Directory.GetFileSystemEntries(_folder.Path));
    }

    [Fact]
    public async Task RenderAsync_UnreadablePoster_ThrowsWithTheReason()
    {
        await SkipWithoutFfmpegAsync();
        var posterPath = _folder.File("poster.jpg");
        await File.WriteAllTextAsync(posterPath, "not an image", TestContext.Current.CancellationToken);
        var movie = TestTitles.WheelTitle(1);

        var exception = await Assert.ThrowsAsync<FfmpegException>(() => SpinVideoRenderer.RenderAsync(
            "ffmpeg", _folder.File("spin.mp4"), movie, [movie], posterPath, TestContext.Current.CancellationToken));

        Assert.Contains("ffmpeg exited with code", exception.Message, StringComparison.Ordinal);
        Assert.Equal([posterPath], Directory.GetFileSystemEntries(_folder.Path));
    }

    private static async Task SkipWithoutFfmpegAsync()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("ffmpeg", "-hide_banner -h filter=ass") { RedirectStandardOutput = true });
            var help = await process!.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            Assert.SkipUnless(help.StartsWith("Filter ass", StringComparison.Ordinal), "This ffmpeg has no libass.");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Assert.Skip("There is no ffmpeg on the path.");
        }
    }
}
