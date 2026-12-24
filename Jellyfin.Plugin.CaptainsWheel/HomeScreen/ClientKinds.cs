namespace Jellyfin.Plugin.CaptainsWheel.HomeScreen;

/// <summary>
/// Recognizes clients by the name they report to Jellyfin.
/// </summary>
internal static class ClientKinds
{
    /// <summary>
    /// Gets the kind of a client.
    /// </summary>
    /// <param name="clientName">The name of the client, for example "Jellyfin Android TV".</param>
    /// <returns>The kind.</returns>
    public static ClientKind FromName(string clientName)
    {
        if (Contains("Roku"))
        {
            return ClientKind.Roku;
        }

        // Do not match "iOS": "Jellyfin iOS" is the phone app, which wraps the web client.
        if (Contains("Swiftfin") || Contains("tvOS"))
        {
            return ClientKind.AppleTv;
        }

        return Contains("Android TV") || clientName.StartsWith("Jellyfin", StringComparison.OrdinalIgnoreCase)
            ? ClientKind.MultiPart
            : ClientKind.Unknown;

        bool Contains(string part) => clientName.Contains(part, StringComparison.OrdinalIgnoreCase);
    }
}
