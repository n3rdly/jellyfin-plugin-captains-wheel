using Jellyfin.Data.Enums;
using Jellyfin.Plugin.CaptainsWheel.Titles;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.CaptainsWheel.Api;

/// <summary>
/// Returns the movies and TV shows on the requesting account's wheel.
/// </summary>
public class WheelTitlesController : WheelControllerBase
{
    private const int MaxGenres = 4;

    private readonly WheelLibrary _wheelLibrary;
    private readonly EpisodeFinder _episodeFinder;

    /// <summary>
    /// Initializes a new instance of the <see cref="WheelTitlesController"/> class.
    /// </summary>
    /// <param name="userManager">Instance of the <see cref="IUserManager"/> interface.</param>
    /// <param name="wheelLibrary">Instance of the <see cref="WheelLibrary"/> class.</param>
    /// <param name="episodeFinder">Instance of the <see cref="EpisodeFinder"/> class.</param>
    public WheelTitlesController(IUserManager userManager, WheelLibrary wheelLibrary, EpisodeFinder episodeFinder)
        : base(userManager)
    {
        _wheelLibrary = wheelLibrary;
        _episodeFinder = episodeFinder;
    }

    /// <summary>
    /// Gets everything on the wheel, with just the details that its slices and the filters need.
    /// </summary>
    /// <returns>The titles.</returns>
    [HttpGet("Titles")]
    public IActionResult GetTitles()
    {
        if (GetRequestingUser() is not { } user)
        {
            return Forbid();
        }

        var watchedIds = _wheelLibrary.GetWatchedIds(user);
        var libraries = _wheelLibrary.GetLibraries(user);
        var titles = _wheelLibrary.GetWheel(user).Select(title => new
        {
            title.Id,
            title.Kind,
            title.Name,
            title.Year,
            title.Genres,
            libraries = libraries.Where(library => library.TitleIds.Contains(title.Id)).Select(library => library.Name),
            isWatched = watchedIds.Contains(title.Id)
        });
        var json = SerializeJson(titles);
        Response.Headers.Vary = "Authorization"; // accounts can share a browser cache, but not a wheel
        return Revalidated(json, "application/json", EntityTag.Compute(json));
    }

    /// <summary>
    /// Gets the details of a title. The page requests them before it spins, which also confirms
    /// that the title is still on the wheel and can be played.
    /// </summary>
    /// <param name="titleId">The id of the movie or series.</param>
    /// <returns>
    /// The title, or status 404 if it is not on the wheel, or is a series without any episodes.
    /// </returns>
    [HttpGet("Titles/{titleId:guid}")]
    public IActionResult GetTitle(Guid titleId)
    {
        if (GetRequestingUser() is not { } user)
        {
            return Forbid();
        }

        var id = titleId.ToString("N");
        var title = _wheelLibrary.GetWheel(user).FirstOrDefault(title => string.Equals(title.Id, id, StringComparison.Ordinal));
        if (title is null)
        {
            return NotFound();
        }

        var episodes = title.Kind == BaseItemKind.Series ? _episodeFinder.Find(user, titleId) : null;
        if (title.Kind == BaseItemKind.Series && episodes is null)
        {
            return NotFound();
        }

        return UncachedJson(new
        {
            title.Id,
            title.Kind,
            title.Name,
            title.Year,
            title.Minutes,
            title.Rating,
            genres = title.Genres.Take(MaxGenres),
            title.Overview,
            title.PosterTag,
            positionTicks = episodes is null ? _wheelLibrary.GetPositionTicks(user, title) : 0,
            episodes
        });
    }
}
