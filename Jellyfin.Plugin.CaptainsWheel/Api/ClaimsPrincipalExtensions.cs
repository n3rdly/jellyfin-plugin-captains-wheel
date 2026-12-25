using System.Security.Claims;

namespace Jellyfin.Plugin.CaptainsWheel.Api;

internal static class ClaimsPrincipalExtensions
{
    // Jellyfin defines these in Jellyfin.Api, which is not available to plugins.
    private const string UserIdClaim = "Jellyfin-UserId";
    private const string ClientClaim = "Jellyfin-Client";

    // Null for API keys, which belong to no account.
    public static Guid? GetUserId(this ClaimsPrincipal principal)
        => Guid.TryParse(principal.FindFirst(UserIdClaim)?.Value, out var id) && id != Guid.Empty ? id : null;

    public static string GetClientName(this ClaimsPrincipal principal)
        => principal.FindFirst(ClientClaim)?.Value ?? string.Empty;
}
