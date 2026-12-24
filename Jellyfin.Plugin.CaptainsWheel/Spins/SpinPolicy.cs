using Jellyfin.Plugin.CaptainsWheel.Titles;

namespace Jellyfin.Plugin.CaptainsWheel.Spins;

/// <summary>
/// Decides whether an account may still see a spin that was made earlier.
/// </summary>
internal sealed class SpinPolicy
{
    private readonly string _controlsFingerprint;
    private readonly HashSet<Guid> _movieIds;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpinPolicy"/> class.
    /// </summary>
    /// <param name="controlsFingerprint">The fingerprint of the account's current parental controls.</param>
    /// <param name="wheel">The movies that are on the account's wheel now.</param>
    public SpinPolicy(string controlsFingerprint, IEnumerable<WheelTitle> wheel)
    {
        _controlsFingerprint = controlsFingerprint;
        _movieIds = wheel.Select(movie => Guid.Parse(movie.Id)).ToHashSet();
    }

    /// <summary>
    /// Gets a value indicating whether there is anything to spin for.
    /// </summary>
    public bool HasMovies => _movieIds.Count > 0;

    /// <summary>
    /// Determines whether a spin may be shown.
    /// </summary>
    /// <param name="spin">The spin, if there is one.</param>
    /// <returns><c>true</c> if there is a spin and it may be shown.</returns>
    public bool Allows(Spin? spin)
        => spin is not null
            && string.Equals(spin.ControlsFingerprint, _controlsFingerprint, StringComparison.Ordinal)
            && _movieIds.Contains(spin.MovieId);
}
