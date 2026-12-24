using System.Security.Cryptography;

namespace Jellyfin.Plugin.CaptainsWheel.Api;

/// <summary>
/// Creates entity tags for HTTP caching.
/// </summary>
internal static class EntityTag
{
    // 96 bits make an accidental match practically impossible and keep the header short.
    private const int HashLength = 12;

    /// <summary>
    /// Computes the entity tag for some content.
    /// </summary>
    /// <param name="content">The content.</param>
    /// <returns>The tag, including its quotes.</returns>
    public static string Compute(ReadOnlySpan<byte> content)
        => '"' + Convert.ToHexStringLower(SHA256.HashData(content).AsSpan(0, HashLength)) + '"';
}
