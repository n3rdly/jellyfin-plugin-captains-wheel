using Jellyfin.Plugin.CaptainsWheel.Titles;

namespace Jellyfin.Plugin.CaptainsWheel.Spins;

// Decides whether an account may still see a spin that was made earlier.
internal sealed class SpinPolicy
{
    private readonly string _controlsFingerprint;
    private readonly HashSet<Guid> _movieIds;

    public SpinPolicy(string controlsFingerprint, IEnumerable<WheelTitle> wheel)
    {
        _controlsFingerprint = controlsFingerprint;
        _movieIds = wheel.Select(movie => Guid.Parse(movie.Id)).ToHashSet();
    }

    public bool HasMovies => _movieIds.Count > 0;

    public bool Allows(Spin? spin)
        => spin is not null
            && string.Equals(spin.ControlsFingerprint, _controlsFingerprint, StringComparison.Ordinal)
            && _movieIds.Contains(spin.MovieId);
}
