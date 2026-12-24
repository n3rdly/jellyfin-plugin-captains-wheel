namespace Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;

/// <summary>
/// The dimensions, in pixels, and the colors of a spin video. The wheel is so large that only its
/// right edge is in the picture, which keeps the titles readable from a sofa.
/// </summary>
/// <remarks>
/// Colors are in the BGR order of subtitle scripts. They match those in style.css and wheel.js.
/// </remarks>
internal static class WheelDesign
{
    /// <summary>
    /// The width of the video.
    /// </summary>
    public const int Width = 1920;

    /// <summary>
    /// The height of the video.
    /// </summary>
    public const int Height = 1080;

    /// <summary>
    /// The wheel's radius.
    /// </summary>
    public const double Radius = 1500;

    /// <summary>
    /// The right edge of the wheel.
    /// </summary>
    public const double RimX = 1130;

    /// <summary>
    /// The horizontal center of the wheel, which is left of the picture.
    /// </summary>
    public const double CenterX = RimX - Radius;

    /// <summary>
    /// The vertical center of the wheel and the pointer.
    /// </summary>
    public const double CenterY = Height / 2;

    /// <summary>
    /// The angle of one slice, in radians.
    /// </summary>
    public const double SliceAngle = 46 / Radius;

    /// <summary>
    /// The left edge of the title and the poster.
    /// </summary>
    public const int TextX = 1225;

    /// <summary>
    /// The color behind the wheel.
    /// </summary>
    public const string BackgroundColor = "140B2B";

    /// <summary>
    /// The color of the rim.
    /// </summary>
    public const string RimColor = "2B1F7D";

    /// <summary>
    /// The color of the pegs and the title.
    /// </summary>
    public const string PegColor = "C4E2F0";

    /// <summary>
    /// The color of the pointer.
    /// </summary>
    public const string PointerColor = "E6F6FF";

    /// <summary>
    /// The color of the winner's year, running time and rating.
    /// </summary>
    public const string FactsColor = "A0A9C9";

    /// <summary>
    /// The colors of the slices and their titles, which repeat around the wheel.
    /// </summary>
    public static readonly (string Fill, string Text)[] SliceColors =
    [
        ("3CB2E3", "140B2B"), // mustard
        ("786F1F", "DBEEF7"), // teal
        ("C4E2F0", "140B2B"), // ivory
        ("2D45C8", "E6F6FF"), // red
        ("522A3D", "C4E2F0"), // purple
    ];
}
