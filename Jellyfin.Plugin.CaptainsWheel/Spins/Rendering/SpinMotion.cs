namespace Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;

/// <summary>
/// The movement of the wheel in a spin video. Picture, lettering and sound are made separately and
/// stay in sync because all of them follow this.
/// </summary>
/// <remarks>
/// Positions are measured in slices. At position 0 the pointer is at the middle of slice 0. There
/// is a peg halfway between any two slices, so the first one passes at position 0.5.
/// </remarks>
internal static class SpinMotion
{
    /// <summary>
    /// The time the wheel turns, in seconds.
    /// </summary>
    public const double SpinSeconds = 7;

    /// <summary>
    /// The length of the video, in seconds.
    /// </summary>
    public const double TotalSeconds = SpinSeconds + 4.5;

    /// <summary>
    /// The time at which the winner is revealed, in seconds.
    /// </summary>
    public const double RevealAt = SpinSeconds + 0.4;

    /// <summary>
    /// The number of frames per second.
    /// </summary>
    public const int FrameRate = 30;

    /// <summary>
    /// The index of the last frame in which the wheel moves.
    /// </summary>
    public const int LastSpinFrame = (int)(SpinSeconds * FrameRate);

    /// <summary>
    /// The number of slices that pass the pointer before the winner does.
    /// </summary>
    public const int SlicesPassed = 80;

    // However far the wheel turns, it crosses about this many slices in the final seconds. That
    // keeps the end exciting and the last titles readable.
    private const double FinalSlices = 5;
    private const double FinalSeconds = 2;

    /// <summary>
    /// Gets the position of the wheel.
    /// </summary>
    /// <param name="seconds">The time in the video.</param>
    /// <param name="stop">The position at which the wheel stops.</param>
    /// <returns>The position.</returns>
    public static double GetPosition(double seconds, double stop)
        => seconds >= SpinSeconds
            ? stop
            : stop - (stop * Math.Pow(1 - (seconds / SpinSeconds), GetEasing(stop)));

    /// <summary>
    /// Gets the time at which the wheel reaches a position. This is the inverse of <see cref="GetPosition"/>.
    /// </summary>
    /// <param name="position">The position.</param>
    /// <param name="stop">The position at which the wheel stops.</param>
    /// <returns>The time in the video, in seconds.</returns>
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
