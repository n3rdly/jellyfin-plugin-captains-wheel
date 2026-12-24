namespace Jellyfin.Plugin.CaptainsWheel.HomeScreen;

/// <summary>
/// The kinds of Jellyfin client, by how the wheel has to be presented in them.
/// </summary>
internal enum ClientKind
{
    /// <summary>
    /// An unknown client, such as a music player. It does not get the wheel.
    /// </summary>
    Unknown,

    /// <summary>
    /// A client that plays the parts of a multi-part movie one after the other: the web client,
    /// the phone and desktop apps that wrap it, and Android TV.
    /// </summary>
    MultiPart,

    /// <summary>
    /// The Roku app, which needs a playlist instead of a multi-part movie.
    /// </summary>
    Roku,

    /// <summary>
    /// Swiftfin on Apple TV, which needs a playlist as well.
    /// </summary>
    AppleTv
}
