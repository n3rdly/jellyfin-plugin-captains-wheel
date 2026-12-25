using System.Text.Json;

namespace Jellyfin.Plugin.CaptainsWheel;

internal static class JsonFile
{
    // Writes to a temporary file first, so a crash or power cut never leaves half a file. Only the account
    // Jellyfin runs as can read it.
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
