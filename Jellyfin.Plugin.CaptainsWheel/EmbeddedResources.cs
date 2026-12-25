namespace Jellyfin.Plugin.CaptainsWheel;

internal static class EmbeddedResources
{
    // The path is relative to the Resources folder, for example "tv/cover.png".
    public static Stream Open(string path)
        => typeof(EmbeddedResources).Assembly.GetManifestResourceStream(path)
            ?? throw new FileNotFoundException("The file is not embedded in the Captain's Wheel plugin.", path);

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
