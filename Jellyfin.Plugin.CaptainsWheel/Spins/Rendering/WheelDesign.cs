namespace Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;

// The wheel is so large that only its right edge is in the picture. That keeps the titles readable from the
// sofa. Colors are in the BGR order of subtitle scripts, and match style.css and wheel.js.
internal static class WheelDesign
{
    public const int Width = 1920;
    public const int Height = 1080;

    public const double Radius = 1500;
    public const double RimX = 1130; // the right edge of the wheel
    public const double CenterX = RimX - Radius; // left of the picture
    public const double CenterY = Height / 2;
    public const double SliceAngle = 46 / Radius; // in radians
    public const int TextX = 1225; // the left edge of the title and the poster

    public const string BackgroundColor = "140B2B";
    public const string RimColor = "2B1F7D";
    public const string PegColor = "C4E2F0"; // also of the title
    public const string PointerColor = "E6F6FF";
    public const string FactsColor = "A0A9C9";

    public static readonly (string Fill, string Text)[] SliceColors =
    [
        ("3CB2E3", "140B2B"), // mustard
        ("786F1F", "DBEEF7"), // teal
        ("C4E2F0", "140B2B"), // ivory
        ("2D45C8", "E6F6FF"), // red
        ("522A3D", "C4E2F0"), // purple
    ];
}
