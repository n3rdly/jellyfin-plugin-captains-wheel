namespace Jellyfin.Plugin.CaptainsWheel.Api;

internal sealed record WebAsset(string FileName, byte[] Content, string ContentType, string EntityTag);
