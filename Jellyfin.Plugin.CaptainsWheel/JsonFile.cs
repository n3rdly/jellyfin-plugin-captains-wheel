using System.Text.Json;

namespace Jellyfin.Plugin.CaptainsWheel;

/// <summary>
/// Writes the plugin's own data files.
/// </summary>
internal static class JsonFile
{
    /// <summary>
    /// Replaces a file with new content.
    /// </summary>
    /// <remarks>
    /// The content is written to a temporary file that then replaces the original, so a crash
    /// or power cut never leaves a partial file. Only the account Jellyfin runs as can read it.
    /// </remarks>
    /// <typeparam name="T">The type of the content.</typeparam>
    /// <param name="path">The path of the file. Its folder must exist.</param>
    /// <param name="value">The content.</param>
    public static void Write<T>(string path, T value)
    {
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        var temporaryPath = path + ".tmp";
        using (var stream = new FileStream(temporaryPath, options))
        {
            JsonSerializer.Serialize(stream, value);
            stream.Flush(flushToDisk: true);
        }

        File.Move(temporaryPath, path, overwrite: true);
    }
}
