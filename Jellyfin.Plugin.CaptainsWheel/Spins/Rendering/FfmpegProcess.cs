using System.ComponentModel;
using System.Diagnostics;

namespace Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;

internal static class FfmpegProcess
{
    private const int MaxErrorLength = 600;
    private static readonly TimeSpan _timeout = TimeSpan.FromMinutes(3);

    // The arguments don't go through a shell, so they need no escaping.
    public static async Task RunAsync(
        string ffmpegPath,
        IEnumerable<string> arguments,
        string workingFolder,
        Func<Stream, CancellationToken, Task> writeInputAsync,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        using var process = Start(ffmpegPath, arguments, workingFolder);
        try
        {
            LowerPriority(process);
            await CommunicateAsync(process, writeInputAsync, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"ffmpeg took longer than {_timeout.TotalMinutes} minutes.", ex);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
    }

    private static Process Start(string ffmpegPath, IEnumerable<string> arguments, string workingFolder)
    {
        var startInfo = new ProcessStartInfo(ffmpegPath, arguments)
        {
            WorkingDirectory = workingFolder,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        return Process.Start(startInfo) ?? throw new FfmpegException("ffmpeg did not start.");
    }

    private static async Task CommunicateAsync(
        Process process,
        Func<Stream, CancellationToken, Task> writeInputAsync,
        CancellationToken cancellationToken)
    {
        // Has to be read while writing, or ffmpeg blocks once the pipe for its errors is full.
        var readErrors = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            await writeInputAsync(process.StandardInput.BaseStream, cancellationToken).ConfigureAwait(false);
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // ffmpeg closed its input because it failed. The exit code below reports why.
        }

        var errors = await readErrors.ConfigureAwait(false);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            var summary = errors.Length > MaxErrorLength ? errors[..MaxErrorLength] : errors;
            throw new FfmpegException($"ffmpeg exited with code {process.ExitCode}: {summary}");
        }
    }

    // Playback for users comes first.
    private static void LowerPriority(Process process)
    {
        try
        {
            process.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        {
            // Not permitted in some containers, or the process has already exited. It works at
            // normal priority too, and an early exit is reported by its exit code.
        }
    }
}
