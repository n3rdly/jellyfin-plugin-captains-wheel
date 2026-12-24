using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.TV;
using MediaBrowser.Model.Querying;

namespace Jellyfin.Plugin.CaptainsWheel.Titles;

/// <summary>
/// Finds the episodes an account can start a series with.
/// </summary>
public sealed class EpisodeFinder
{
    private const int SpecialsSeason = 0;

    private readonly ILibraryManager _libraryManager;
    private readonly ITVSeriesManager _seriesManager;
    private readonly IUserDataManager _userDataManager;

    /// <summary>
    /// Initializes a new instance of the <see cref="EpisodeFinder"/> class.
    /// </summary>
    /// <param name="libraryManager">Instance of the <see cref="ILibraryManager"/> interface.</param>
    /// <param name="seriesManager">Instance of the <see cref="ITVSeriesManager"/> interface.</param>
    /// <param name="userDataManager">Instance of the <see cref="IUserDataManager"/> interface.</param>
    public EpisodeFinder(ILibraryManager libraryManager, ITVSeriesManager seriesManager, IUserDataManager userDataManager)
    {
        _libraryManager = libraryManager;
        _seriesManager = seriesManager;
        _userDataManager = userDataManager;
    }

    /// <summary>
    /// Finds the first episode of a series, and the one to continue with.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <param name="seriesId">The id of the series.</param>
    /// <returns>The episodes, or <c>null</c> if the series has none that can be played.</returns>
    public EpisodeChoices? Find(User user, Guid seriesId)
    {
        if (_libraryManager.GetItemById(seriesId) is not Series series)
        {
            return null;
        }

        var episodes = GetEpisodes(user, series);
        if (episodes.Count == 0)
        {
            return null;
        }

        var first = episodes[0];
        var seasonCount = episodes
            .Where(episode => episode.ParentIndexNumber is not null and not SpecialsSeason)
            .DistinctBy(episode => episode.ParentIndexNumber)
            .Count();
        return new EpisodeChoices(Describe(user, first), FindNext(user, series, first) is { } next ? Describe(user, next) : null, seasonCount);
    }

    private WheelEpisode Describe(User user, Episode episode)
        => new(
            Id: episode.Id.ToString("N"),
            Name: episode.Name ?? string.Empty,
            Season: episode.ParentIndexNumber,
            Number: episode.IndexNumber,
            PositionTicks: _userDataManager.GetPositionTicks(user, episode));

    // All episodes that are on the server, in the order to watch them. Specials come last, because
    // nobody wants to start a series with them.
    private List<Episode> GetEpisodes(User user, Series series)
    {
        var query = new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Episode],
            SeriesPresentationUniqueKey = series.GetPresentationUniqueKey(),
            IsVirtualItem = false,
            DtoOptions = new DtoOptions(false)
        };

        return _libraryManager.GetItemList(query)
            .OfType<Episode>()
            .OrderBy(episode => episode.ParentIndexNumber == SpecialsSeason)
            .ThenBy(episode => episode.ParentIndexNumber ?? int.MaxValue)
            .ThenBy(episode => episode.IndexNumber ?? int.MaxValue)
            .ToList();
    }

    private Episode? FindNext(User user, Series series, Episode first)
    {
        // The same as "Next Up" on the page of the series. That includes a half-watched episode.
        var query = new NextUpQuery { User = user, SeriesId = series.Id, Limit = 1, EnableResumable = true };
        if (_seriesManager.GetNextUp(query, new DtoOptions(false)).Items is not [Episode next, ..])
        {
            return null;
        }

        // Jellyfin suggests the first episode to accounts that have not started the series.
        var hasStarted = next.Id != first.Id || _userDataManager.GetPositionTicks(user, next) > 0;
        return hasStarted ? next : null;
    }
}
