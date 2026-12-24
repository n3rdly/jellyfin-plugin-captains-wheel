namespace Jellyfin.Plugin.CaptainsWheel.Api;

/// <summary>
/// A static file of the web page.
/// </summary>
/// <param name="FileName">The file name.</param>
/// <param name="Content">The content.</param>
/// <param name="ContentType">The MIME type.</param>
/// <param name="EntityTag">The entity tag.</param>
internal sealed record WebAsset(string FileName, byte[] Content, string ContentType, string EntityTag);
