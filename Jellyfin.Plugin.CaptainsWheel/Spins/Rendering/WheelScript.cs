using System.Globalization;
using System.Text;
using Jellyfin.Plugin.CaptainsWheel.Titles;
using static Jellyfin.Plugin.CaptainsWheel.Spins.Rendering.SpinMotion;
using static Jellyfin.Plugin.CaptainsWheel.Spins.Rendering.WheelDesign;

namespace Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;

/// <summary>
/// Creates the subtitle script that draws everything on top of the slices: the titles, the pegs, the
/// rim, the pointer and the result. Jellyfin's ffmpeg can render such scripts, so the plugin needs
/// no graphics library of its own.
/// </summary>
/// <remarks>
/// The format is Advanced SubStation Alpha. Its commands are in braces: \an is the alignment, \pos
/// the position, \frz the angle, \fs the font size, \1c the fill color, \3c the outline color, and
/// \p starts a drawing.
/// </remarks>
internal sealed class WheelScript
{
    // Higher layers are on top.
    private const int RimLayer = 1;
    private const int TitleLayer = 2;
    private const int PegLayer = 3;
    private const int FrontLayer = 4;

    private const string DrawingStyle = "D";
    private const string TextStyle = "T";

    private const int PegRadius = 5;
    private const int PegCorners = 8;
    private const int TitleMargin = 26; // between a title and the rim

    // A passing peg pushes the pointer aside for this part of a slice.
    private const double FlickLength = 0.3;
    private const double FlickDegrees = -50;

    // Keep extreme titles from covering the whole picture.
    private const int MaxSliceTitle = 60;
    private const int MaxPassingTitle = 70;
    private const int MaxResultTitle = 90;
    private const int MaxFacts = 80;

    private readonly StringBuilder _script = new(4_000_000);
    private readonly IReadOnlyList<string> _titles;
    private readonly double _stop;

    private WheelScript(IReadOnlyList<string> titles, double stop)
    {
        _titles = titles;
        _stop = stop;
    }

    /// <summary>
    /// Creates the script for a video.
    /// </summary>
    /// <param name="winner">The movie the wheel lands on.</param>
    /// <param name="titles">The titles on the slices, starting with slice 0.</param>
    /// <param name="stop">The position at which the wheel stops.</param>
    /// <param name="hasPoster">Whether to leave room for the winner's poster.</param>
    /// <returns>The script.</returns>
    public static string Create(WheelTitle winner, IReadOnlyList<string> titles, double stop, bool hasPoster)
    {
        ArgumentOutOfRangeException.ThrowIfZero(titles.Count);

        var script = new WheelScript(titles, stop);
        script.AddHeader();
        script.AddTurningWheel();
        script.AddRim();
        script.AddPassingTitles();
        script.AddResult(winner, hasPoster);
        return script._script.ToString();
    }

    private void AddHeader()
    {
        _script
            .Append("[Script Info]\nScriptType: v4.00+\n")
            .Append(CultureInfo.InvariantCulture, $"PlayResX: {Width}\nPlayResY: {Height}\n")
            .Append("WrapStyle: 0\nScaledBorderAndShadow: yes\n\n")
            .Append("[V4+ Styles]\n")
            .Append("Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\n")
            .Append("Style: " + DrawingStyle + ",Big Shoulders,42,&H00FFFFFF,&H00FFFFFF,&H00000000,&H00000000,-1,0,0,0,100,100,0,0,1,0,0,7,0,0,0,1\n")
            .Append(CultureInfo.InvariantCulture, $"Style: {TextStyle},Big Shoulders,110,&H00{PegColor},&H00FFFFFF,&H00000000,&H00000000,-1,0,0,0,100,100,0,0,1,0,0,7,{TextX},50,0,1\n\n")
            .Append("[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\n");
    }

    // The script has no way to turn the wheel, so every frame is described on its own. The last one
    // is held until the end.
    private void AddTurningWheel()
    {
        // The number of slices between the pointer and the top of the picture.
        var visibleSlices = (int)Math.Ceiling(Math.Asin((CenterY + 60) / Radius) / SliceAngle);
        for (var frame = 0; frame <= LastSpinFrame; frame++)
        {
            var from = FrameTime(frame);
            var to = frame == LastSpinFrame ? TotalSeconds : FrameTime(frame + 1);
            var position = GetPosition(from, _stop);
            var pegs = new StringBuilder($"{{\\an7\\pos(0,0)\\p4\\1c&H{PegColor}&}}");
            for (var slice = (int)Math.Floor(position) - visibleSlices; slice <= (int)Math.Ceiling(position) + visibleSlices; slice++)
            {
                var angle = (slice - position) * SliceAngle;
                AddSliceTitle(from, to, slice, angle);
                DrawPeg(pegs, angle + (SliceAngle / 2));
            }

            AddEvent(PegLayer, from, to, DrawingStyle, pegs.ToString());
            AddPointer(from, to, position, isMoving: frame < LastSpinFrame);
        }
    }

    private void AddSliceTitle(double from, double to, int slice, double angle)
    {
        var x = CenterX + (Math.Cos(angle) * (Radius - TitleMargin));
        var y = CenterY + (Math.Sin(angle) * (Radius - TitleMargin));
        var degrees = -angle * 180 / Math.PI;
        var color = SliceColors[Wrap(slice, SliceColors.Length)].Text;
        var title = Clean(_titles[Wrap(slice, _titles.Count)], MaxSliceTitle);
        AddEvent(TitleLayer, from, to, DrawingStyle, string.Create(
            CultureInfo.InvariantCulture,
            $"{{\\an6\\q2\\pos({x:0.##},{y:0.##})\\frz{degrees:0.###}\\1c&H{color}&}}{title}"));
    }

    private void AddPointer(double from, double to, double position, bool isMoving)
    {
        var sincePeg = position + 0.5 - Math.Floor(position + 0.5);
        var degrees = isMoving && sincePeg < FlickLength ? (FlickLength - sincePeg) * FlickDegrees : 0;
        AddEvent(FrontLayer, from, to, DrawingStyle, string.Create(
            CultureInfo.InvariantCulture,
            $"{{\\an7\\pos({RimX + 62},{CenterY})\\frz{degrees:0.#}\\p1\\1c&H{PointerColor}&\\3c&H{BackgroundColor}&\\bord4}}m 0 -24 l -78 0 0 24"));
    }

    // A single outline: one way along the outside of the rim, and back along the inside.
    private void AddRim()
    {
        const int HalfWidth = 10;
        const int Steps = 30;
        const double StepAngle = 0.015;

        var rim = new StringBuilder($"{{\\an7\\pos(0,0)\\p4\\1c&H{RimColor}&}}m ");
        for (var i = -Steps; i <= Steps; i++)
        {
            if (i == -Steps + 1)
            {
                rim.Append("l "); // draw lines from here on
            }

            rim.Append(PointOnWheel(Radius + HalfWidth, i * StepAngle)).Append(' ');
        }

        for (var i = Steps; i >= -Steps; i--)
        {
            rim.Append(PointOnWheel(Radius - HalfWidth, i * StepAngle)).Append(' ');
        }

        AddEvent(RimLayer, 0, TotalSeconds, DrawingStyle, rim.ToString());
    }

    // Shows the title at the pointer next to the wheel. Consecutive frames with the same title share
    // an event, which keeps the script small.
    private void AddPassingTitles()
    {
        for (var frame = 0; frame < LastSpinFrame;)
        {
            var slice = SliceAtPointer(frame);
            var end = frame + 1;
            while (end < LastSpinFrame && SliceAtPointer(end) == slice)
            {
                end++;
            }

            AddEvent(
                FrontLayer,
                FrameTime(frame),
                end == LastSpinFrame ? RevealAt : FrameTime(end),
                TextStyle,
                $"{{\\an4\\pos({TextX},{CenterY})}}" + Clean(_titles[slice % _titles.Count], MaxPassingTitle));
            frame = end;
        }

        int SliceAtPointer(int frame) => (int)Math.Round(GetPosition(FrameTime(frame), _stop));
    }

    private void AddResult(WheelTitle winner, bool hasPoster)
    {
        List<string> facts = [];
        if (winner.Year is { } year)
        {
            facts.Add(year.ToString(CultureInfo.InvariantCulture));
        }

        if (winner.Minutes is { } minutes)
        {
            facts.Add(minutes >= 60 ? $"{minutes / 60} h {minutes % 60} min" : $"{minutes} min");
        }

        if (!string.IsNullOrWhiteSpace(winner.Rating))
        {
            facts.Add(winner.Rating);
        }

        // Smaller and below the poster if there is one, otherwise level with the pointer.
        var place = hasPoster ? $"{{\\an7\\pos({TextX},690)\\fs84}}" : $"{{\\an4\\pos({TextX},{CenterY})}}";
        AddEvent(
            FrontLayer,
            RevealAt,
            TotalSeconds,
            TextStyle,
            place + Clean(winner.Name, MaxResultTitle) + $"\\N{{\\fs44\\1c&H{FactsColor}&}}" + Clean(string.Join(", ", facts), MaxFacts));
    }

    private void AddEvent(int layer, double from, double to, string style, string text) =>
        _script
            .Append(CultureInfo.InvariantCulture, $"Dialogue: {layer},{FormatTime(from)},{FormatTime(to)},{style},,0,0,0,,")
            .Append(text)
            .Append('\n');

    // At this size an octagon looks like a circle, and is much shorter to describe.
    private static void DrawPeg(StringBuilder drawing, double angle)
    {
        var x = CenterX + (Math.Cos(angle) * Radius);
        var y = CenterY + (Math.Sin(angle) * Radius);
        drawing.Append("m ");
        for (var corner = 0; corner < PegCorners; corner++)
        {
            if (corner == 1)
            {
                drawing.Append("l "); // draw lines from here on
            }

            var direction = corner * Math.PI / (PegCorners / 2);
            drawing.Append(FormatPoint(x + (PegRadius * Math.Cos(direction)), y + (PegRadius * Math.Sin(direction)))).Append(' ');
        }
    }

    private static double FrameTime(int frame) => frame / (double)FrameRate;

    // Unlike %, this never returns a negative number. Slices before the first one have those.
    private static int Wrap(int number, int length) => ((number % length) + length) % length;

    private static string PointOnWheel(double radius, double angle) =>
        FormatPoint(CenterX + (Math.Cos(angle) * radius), CenterY + (Math.Sin(angle) * radius));

    // Drawings use \p4, which means that coordinates are in eighths of a pixel.
    private static string FormatPoint(double x, double y) =>
        string.Create(CultureInfo.InvariantCulture, $"{Math.Round(x * 8):0} {Math.Round(y * 8):0}");

    // Times only have two decimals. They are rounded down so that every event starts just before its
    // frame. Rounded up, a frame could fall between two events and show neither.
    private static string FormatTime(double seconds)
    {
        var hundredths = Math.Max(0, (long)Math.Floor((seconds * 100) - (seconds > 0 ? 0.5 : 0)));
        return string.Create(CultureInfo.InvariantCulture, $"0:00:{hundredths / 100:00}.{hundredths % 100:00}");
    }

    // Titles are untrusted. Without this, one with braces or backslashes could inject commands.
    private static string Clean(string text, int maxLength)
    {
        var clean = new StringBuilder();
        foreach (var character in text.EnumerateRunes().Take(maxLength))
        {
            clean.Append(character.Value switch
            {
                '{' => "(",
                '}' => ")",
                '\\' => "/",
                _ when Rune.IsControl(character) => " ",
                _ => character.ToString(),
            });
        }

        return clean.ToString().Trim();
    }
}
