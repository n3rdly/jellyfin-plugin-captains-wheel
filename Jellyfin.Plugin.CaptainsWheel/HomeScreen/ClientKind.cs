namespace Jellyfin.Plugin.CaptainsWheel.HomeScreen;

internal enum ClientKind
{
    // Music players and the like. They don't get the wheel.
    Unknown,

    // The web client, the phone and desktop apps that wrap it, and Android TV. They play the parts of a
    // multi-part movie one after the other.
    MultiPart,

    // Needs a playlist instead of a multi-part movie.
    Roku,

    // Swiftfin on Apple TV. Needs a playlist as well.
    AppleTv
}
