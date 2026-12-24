using System.Globalization;
using static Jellyfin.Plugin.CaptainsWheel.Spins.Rendering.SpinMotion;
using static Jellyfin.Plugin.CaptainsWheel.Spins.Rendering.WheelDesign;

namespace Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;

/// <summary>
/// Draws the colored slices of the turning wheel as raw video frames.
/// </summary>
/// <remarks>
/// This touches every pixel of every frame, so it is written for speed: the angle of each pixel is
/// computed once, and turning the wheel only adds an offset before looking up the color in a table.
/// Frames are in YUV 4:2:0 format, which is the luma of every pixel followed by two chroma planes of
/// half the width and height.
/// </remarks>
internal static class SliceFrames
{
    private const int Pixels = Width * Height;
    private const int ChromaPixels = Pixels / 4;

    // Angles are stored as integers, in this many steps per slice.
    private const int StepsPerSlice = 256;

    // The part of a slice that blends into its neighbor. It is about a pixel wide at the rim, which
    // is enough to smooth the edges.
    private const double BlendWidth = 0.016;

    private const ushort OutsideWheel = ushort.MaxValue;

    // The colors repeat after this many steps.
    private static readonly int _stepsPerColorCycle = StepsPerSlice * SliceColors.Length;

    private enum Channel
    {
        Luma,
        Blue,
        Red
    }

    /// <summary>
    /// Writes the frames in which the wheel moves.
    /// </summary>
    /// <param name="output">The stream to write to.</param>
    /// <param name="stop">The position at which the wheel stops.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the writing.</returns>
    public static async Task WriteAsync(Stream output, double stop, CancellationToken cancellationToken)
    {
        var lumaColors = CreateColorTable(Channel.Luma);
        var blueColors = CreateColorTable(Channel.Blue);
        var redColors = CreateColorTable(Channel.Red);
        var lumaAngles = ComputeAngles(Width, Height, pixelSize: 1);
        var chromaAngles = ComputeAngles(Width / 2, Height / 2, pixelSize: 2);

        // The background is only filled in once, because frames reuse the buffer.
        const int BlueStart = Pixels;
        const int RedStart = Pixels + ChromaPixels;
        var frame = new byte[Pixels + (2 * ChromaPixels)];
        Array.Fill(frame, GetBackgroundValue(Channel.Luma), 0, Pixels);
        Array.Fill(frame, GetBackgroundValue(Channel.Blue), BlueStart, ChromaPixels);
        Array.Fill(frame, GetBackgroundValue(Channel.Red), RedStart, ChromaPixels);

        for (var i = 0; i <= LastSpinFrame; i++)
        {
            var offset = (int)(GetPosition(i / (double)FrameRate, stop) * StepsPerSlice) % _stepsPerColorCycle;
            Paint(frame.AsSpan(0, Pixels), lumaAngles, lumaColors, offset);
            Paint(frame.AsSpan(BlueStart, ChromaPixels), chromaAngles, blueColors, offset);
            Paint(frame.AsSpan(RedStart, ChromaPixels), chromaAngles, redColors, offset);
            await output.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
        }
    }

    private static void Paint(Span<byte> plane, ushort[] angles, byte[] colors, int offset)
    {
        for (var i = 0; i < plane.Length; i++)
        {
            if (angles[i] != OutsideWheel)
            {
                plane[i] = colors[angles[i] + offset];
            }
        }
    }

    // Computes the angle of every pixel as seen from the center of the wheel, at position 0.
    private static ushort[] ComputeAngles(int width, int height, int pixelSize)
    {
        // Keeps the angles positive. As a multiple of the color cycle, it does not change any color.
        var positiveOffset = SliceColors.Length * 100;
        var angles = new ushort[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var dx = ((x + 0.5) * pixelSize) - CenterX;
                var dy = ((y + 0.5) * pixelSize) - CenterY;
                var isOutsideWheel = (dx * dx) + (dy * dy) > Radius * Radius;
                var slices = (Math.Atan2(dy, dx) / SliceAngle) + 0.5 + positiveOffset;
                angles[(y * width) + x] = isOutsideWheel ? OutsideWheel : (ushort)((int)Math.Floor(slices * StepsPerSlice) % _stepsPerColorCycle);
            }
        }

        return angles;
    }

    // The table covers the color cycle twice, so that an angle plus an offset never exceeds it. That
    // saves a modulo operation for every pixel.
    private static byte[] CreateColorTable(Channel channel)
    {
        var table = new byte[_stepsPerColorCycle * 2];
        for (var i = 0; i < table.Length; i++)
        {
            var angle = (i % _stepsPerColorCycle) / (double)StepsPerSlice;
            var slice = (int)angle;
            var within = angle - slice; // 0 at one edge of the slice, 1 at the other
            var neighbor = within < BlendWidth ? slice + SliceColors.Length - 1
                : within > 1 - BlendWidth ? slice + 1
                : slice;
            var blend = 0.5 * Math.Max(0, 1 - (Math.Min(within, 1 - within) / BlendWidth));
            var own = ToYuv(SliceColors[slice].Fill, channel);
            var other = ToYuv(SliceColors[neighbor % SliceColors.Length].Fill, channel);
            table[i] = (byte)Math.Round((own * (1 - blend)) + (other * blend));
        }

        return table;
    }

    private static byte GetBackgroundValue(Channel channel) => (byte)Math.Round(ToYuv(BackgroundColor, channel));

    // Converts a color to BT.709 with limited range, which is what players expect of HD video.
    private static double ToYuv(string bgr, Channel channel)
    {
        var blue = Part(0);
        var green = Part(2);
        var red = Part(4);
        var luma = (0.2126 * red) + (0.7152 * green) + (0.0722 * blue);
        return channel switch
        {
            Channel.Luma => 16 + (219 * luma),
            Channel.Blue => 128 + (224 * (blue - luma) / 1.8556),
            _ => 128 + (224 * (red - luma) / 1.5748),
        };

        double Part(int start) => int.Parse(bgr.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
    }
}
