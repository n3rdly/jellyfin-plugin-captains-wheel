using System.Collections.Frozen;

namespace Jellyfin.Plugin.CaptainsWheel.Api;

/// <summary>
/// The static files that can be requested.
/// </summary>
/// <remarks>
/// Files are looked up in this list and never by path, so a request cannot reach anything else.
/// </remarks>
internal static class WebAssets
{
    private const string Html = "text/html; charset=utf-8";
    private const string Css = "text/css; charset=utf-8";
    private const string JavaScript = "text/javascript; charset=utf-8";
    private const string Svg = "image/svg+xml";
    private const string Woff2 = "font/woff2";

    private static readonly FrozenDictionary<string, WebAsset> _assets = new[]
    {
        // The wheel's own page
        Load("page/index.html", Html),
        Load("page/style.css", Css),
        Load("page/main.js", JavaScript),
        Load("page/wheel.js", JavaScript),
        Load("page/session.js", JavaScript),
        Load("page/storage.js", JavaScript),
        Load("page/filter.js", JavaScript),
        Load("page/filterform.js", JavaScript),
        Load("page/play.js", JavaScript),
        Load("page/text.js", JavaScript),
        Load("page/random.js", JavaScript),
        Load("page/font.woff2", Woff2),
        Load("page/favicon.svg", Svg),

        // Added to Jellyfin's web client
        Load("client/home.js", JavaScript),
        Load("client/home.css", Css),
        Load("client/icon.svg", Svg)
    }.ToFrozenDictionary(asset => asset.FileName, StringComparer.Ordinal);

    /// <summary>
    /// Finds a file by its name, without the folder.
    /// </summary>
    /// <param name="fileName">The file name.</param>
    /// <returns>The file, or <c>null</c> if there is none.</returns>
    public static WebAsset? Find(string fileName) => _assets.GetValueOrDefault(fileName);

    private static WebAsset Load(string path, string contentType)
    {
        using var stream = EmbeddedResources.Open(path);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var content = buffer.ToArray();
        return new WebAsset(Path.GetFileName(path), content, contentType, Api.EntityTag.Compute(content));
    }
}
