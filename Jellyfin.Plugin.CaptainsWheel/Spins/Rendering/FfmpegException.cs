namespace Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;

/// <summary>
/// The exception that is thrown when ffmpeg reports an error.
/// </summary>
public sealed class FfmpegException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FfmpegException"/> class.
    /// </summary>
    public FfmpegException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FfmpegException"/> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    public FfmpegException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FfmpegException"/> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The exception that caused this one.</param>
    public FfmpegException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
