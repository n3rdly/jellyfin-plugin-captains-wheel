namespace Jellyfin.Plugin.CaptainsWheel;

/// <summary>
/// Reads the files in the Resources folder, which are embedded in the assembly.
/// </summary>
internal static class EmbeddedResources
{
    /// <summary>
    /// Opens a file for reading.
    /// </summary>
    /// <param name="path">The path below the Resources folder, for example "tv/cover.png".</param>
    /// <returns>The content, to be disposed by the caller.</returns>
    /// <exception cref="FileNotFoundException">The file is not embedded.</exception>
    public static Stream Open(string path)
        => typeof(EmbeddedResources).Assembly.GetManifestResourceStream(path)
            ?? throw new FileNotFoundException("The file is not embedded in the Captain's Wheel plugin.", path);

    /// <summary>
    /// Copies a file to disk, replacing any existing one.
    /// </summary>
    /// <param name="path">The path below the Resources folder.</param>
    /// <param name="destination">The path to write to.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the copy.</returns>
    public static async Task CopyToFileAsync(string path, string destination, CancellationToken cancellationToken)
    {
        var source = Open(path);
        await using (source.ConfigureAwait(false))
        {
            var target = File.Create(destination);
            await using (target.ConfigureAwait(false))
            {
                await source.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
