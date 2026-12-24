using System.Security.Claims;

namespace Jellyfin.Plugin.CaptainsWheel.Api;

/// <summary>
/// Extensions for reading Jellyfin's claims.
/// </summary>
internal static class ClaimsPrincipalExtensions
{
    // Jellyfin defines these in Jellyfin.Api, which is not available to plugins.
    private const string UserIdClaim = "Jellyfin-UserId";
    private const string ClientClaim = "Jellyfin-Client";

    /// <summary>
    /// Gets the id of the signed-in account.
    /// </summary>
    /// <param name="principal">The principal.</param>
    /// <returns>The id, or <c>null</c> for API keys, which belong to no account.</returns>
    public static Guid? GetUserId(this ClaimsPrincipal principal)
        => Guid.TryParse(principal.FindFirst(UserIdClaim)?.Value, out var id) && id != Guid.Empty ? id : null;

    /// <summary>
    /// Gets the name of the client, for example "Jellyfin Roku".
    /// </summary>
    /// <param name="principal">The principal.</param>
    /// <returns>The name, or an empty string if the client gave none.</returns>
    public static string GetClientName(this ClaimsPrincipal principal)
        => principal.FindFirst(ClientClaim)?.Value ?? string.Empty;
}
