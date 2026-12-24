using System.Globalization;
using System.Security.Cryptography;
using Jellyfin.Plugin.CaptainsWheel.Titles;
using static Jellyfin.Plugin.CaptainsWheel.Spins.Rendering.SpinMotion;
using static Jellyfin.Plugin.CaptainsWheel.Spins.Rendering.WheelDesign;

namespace Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;

/// <summary>
/// Makes a video of the wheel landing on a movie, for clients that cannot show the web page.
/// </summary>
/// <remarks>
/// <see cref="SliceFrames"/> draws the colored slices, <see cref="WheelScript"/> everything on top
/// of them, and <see cref="SpinSound"/> makes the sound. ffmpeg combines them.
/// </remarks>
internal static class SpinVideoRenderer
{
    // ffmpeg only gets these fixed names, relative to its working folder. Titles and paths from
    // the library must never become part of its arguments or filters.
    private const string ScriptFile = "wheel.ass";
    private const string SoundFile = "sound.wav";
    private const string FontFile = "font.ttf";
    private const string PosterFile = "poster";
    private const string OutputFile = "out.mp4";

    // Enough to fill the picture after the winner when the wheel stops.
    private const int SlicesAfterWinner = 24;

    /// <summary>
    /// Makes a video.
    /// </summary>
    /// <param name="ffmpegPath">The path of ffmpeg.</param>
    /// <param name="outputPath">The path to write the video to.</param>
    /// <param name="winner">The movie the wheel lands on.</param>
    /// <param name="wheel">All movies on the wheel.</param>
    /// <param name="posterPath">The path of the winner's poster, or <c>null</c> to show none.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the rendering.</returns>
    /// <exception cref="FfmpegException">ffmpeg could not make the video.</exception>
    public static async Task RenderAsync(
        string ffmpegPath,
        string outputPath,
        WheelTitle winner,
        IReadOnlyList<WheelTitle> wheel,
        string? posterPath,
        CancellationToken cancellationToken)
    {
        // Rests up to 0.3 slices off the middle, because always stopping dead center looks fake.
        var stop = SlicesPassed + ((RandomNumberGenerator.GetInt32(61) - 30) / 100.0);
        var hasPoster = posterPath is not null;
        var workingFolder = outputPath + ".work";
        Directory.CreateDirectory(workingFolder);
        try
        {
            var script = WheelScript.Create(winner, ArrangeTitles(winner, wheel), stop, hasPoster);
            await File.WriteAllTextAsync(Path.Combine(workingFolder, ScriptFile), script, cancellationToken).ConfigureAwait(false);
            await File.WriteAllBytesAsync(Path.Combine(workingFolder, SoundFile), SpinSound.CreateWav(stop), cancellationToken).ConfigureAwait(false);
            await EmbeddedResources.CopyToFileAsync("tv/font.ttf", Path.Combine(workingFolder, FontFile), cancellationToken).ConfigureAwait(false);
            if (posterPath is not null)
            {
                File.Copy(posterPath, Path.Combine(workingFolder, PosterFile), overwrite: true);
            }

            await FfmpegProcess.RunAsync(
                ffmpegPath,
                GetArguments(hasPoster),
                workingFolder,
                (input, token) => SliceFrames.WriteAsync(input, stop, token),
                cancellationToken).ConfigureAwait(false);
            File.Move(Path.Combine(workingFolder, OutputFile), outputPath, overwrite: true);
        }
        finally
        {
            Directory.Delete(workingFolder, recursive: true);
        }
    }

    // Other movies from the same wheel in random order, with the winner where the wheel stops.
    private static string[] ArrangeTitles(WheelTitle winner, IReadOnlyList<WheelTitle> wheel)
    {
        var others = wheel
            .Where(movie => !string.Equals(movie.Id, winner.Id, StringComparison.Ordinal))
            .Select(movie => movie.Name)
            .ToArray();
        RandomNumberGenerator.Shuffle<string>(others);

        var titles = new string[SlicesPassed + SlicesAfterWinner];
        for (var i = 0; i < titles.Length; i++)
        {
            titles[i] = i == SlicesPassed || others.Length == 0 ? winner.Name : others[i % others.Length];
        }

        return titles;
    }

    private static string[] GetArguments(bool hasPoster)
    {
        string[] posterInput = hasPoster ? ["-i", PosterFile] : [];
        return
        [
            "-hide_banner", "-loglevel", "error", "-y",

            // Input 0: the slices, as raw frames
            "-f", "rawvideo", "-pix_fmt", "yuv420p", "-s", $"{Width}x{Height}", "-framerate", $"{FrameRate}",
            "-color_range", "tv", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
            "-i", "pipe:0",

            // Input 1: the sound, input 2: the poster
            "-i", SoundFile,
            .. posterInput,

            "-filter_complex", GetFilter(hasPoster),
            "-map", "[v]", "-map", "1:a", "-t", Format(TotalSeconds),

            // H.264 and AAC, which TV clients can play without Jellyfin having to transcode it
            "-c:v", "libx264", "-preset", "veryfast", "-crf", "20", "-profile:v", "high", "-level", "4.0", "-g", "30",
            "-c:a", "aac", "-b:a", "128k", "-ac", "2", "-ar", "48000",
            "-metadata", "title=Spin the wheel", "-movflags", "+faststart", "-f", "mp4", OutputFile
        ];
    }

    private static string GetFilter(bool hasPoster)
    {
        // The input ends when the wheel stops, so the last frame is held for the reveal.
        const string Wheel = "[0:v]tpad=stop_mode=clone:stop_duration=6,ass=" + ScriptFile + ":fontsdir=.";
        const string Output = "format=yuv420p[v]";
        if (!hasPoster)
        {
            return $"{Wheel},{Output}";
        }

        const string Poster = "[2:v]format=rgb24,scale=360:540:force_original_aspect_ratio=decrease:out_color_matrix=bt709:out_range=tv,format=yuva420p[p]";
        return $"{Wheel}[w];{Poster};[w][p]overlay=x={TextX}:y=120:enable='gte(t,{Format(RevealAt)})',{Output}";
    }

    private static string Format(double number) => number.ToString("0.###", CultureInfo.InvariantCulture);
}
