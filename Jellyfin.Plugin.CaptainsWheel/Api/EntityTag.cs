using System.Security.Cryptography;

namespace Jellyfin.Plugin.CaptainsWheel.Api;

internal static class EntityTag
{
    // 96 bits make an accidental match practically impossible and keep the header short.
    private const int HashLength = 12;

    public static string Compute(ReadOnlySpan<byte> content)
        => '"' + Convert.ToHexStringLower(SHA256.HashData(content).AsSpan(0, HashLength)) + '"';
}
