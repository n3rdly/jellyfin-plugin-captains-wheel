namespace Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;

// Picture, lettering and sound are made separately. They stay in sync because all of them follow this.
//
// Positions are measured in slices. At position 0 the pointer is at the middle of slice 0. There is a peg
// halfway between any two slices, so the first one passes at position 0.5.
internal static class SpinMotion
{
    public const double SpinSeconds = 7;
    public const double TotalSeconds = SpinSeconds + 4.5;
    public const double RevealAt = SpinSeconds + 0.4;
    public const int FrameRate = 30;
    public const int LastSpinFrame = (int)(SpinSeconds * FrameRate);
    public const int SlicesPassed = 80; // before the winner

    // However far the wheel turns, it crosses about this many slices in the final seconds. That
    // keeps the end exciting and the last titles readable.
    private const double FinalSlices = 5;
    private const double FinalSeconds = 2;

    public static double GetPosition(double seconds, double stop)
        => seconds >= SpinSeconds
            ? stop
            : stop - (stop * Math.Pow(1 - (seconds / SpinSeconds), GetEasing(stop)));

    // The inverse of GetPosition.
    public static double GetTime(double position, double stop)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(position, stop);
        return SpinSeconds * (1 - Math.Pow(1 - (position / stop), 1 / GetEasing(stop)));
    }

    // The exponent of the deceleration. The page uses the same formula, see wheel.js.
    private static double GetEasing(double stop)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(stop, FinalSlices);
        return Math.Log(stop / FinalSlices) / Math.Log(SpinSeconds / FinalSeconds);
    }
}
