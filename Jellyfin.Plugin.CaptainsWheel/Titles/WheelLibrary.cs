using System.Globalization;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.CaptainsWheel.ParentalControls;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.CaptainsWheel.Titles;

/// <summary>
/// Finds the movies and TV shows on an account's wheel.
/// </summary>
public sealed class WheelLibrary
{
    private const int MaxOverviewLength = 600;

    private readonly ILibraryManager _libraryManager;
    private readonly ControlStore _controlStore;

    /// <summary>
    /// Initializes a new instance of the <see cref="WheelLibrary"/> class.
    /// </summary>
    /// <param name="libraryManager">Instance of the <see cref="ILibraryManager"/> interface.</param>
    /// <param name="controlStore">Instance of the <see cref="ControlStore"/> class.</param>
    public WheelLibrary(ILibraryManager libraryManager, ControlStore controlStore)
    {
        _libraryManager = libraryManager;
        _controlStore = controlStore;
    }

    /// <summary>
    /// Gets the movies and TV shows on an account's wheel.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <returns>The titles.</returns>
    public IReadOnlyList<WheelTitle> GetWheel(User user) => ApplyControls(user, GetTitles(user));

    /// <summary>
    /// Gets only the movies on an account's wheel. TV apps use these, because their wheel is a
    /// video that plays right before the movie.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <returns>The movies.</returns>
    public IReadOnlyList<WheelTitle> GetCaptainsWheel(User user)
        => ApplyControls(user, FindTitles(CreateQuery(user, BaseItemKind.Movie)));

    /// <summary>
    /// Gets the movies and TV shows an account can see in Jellyfin, before the wheel's own
    /// restrictions.
    /// </summary>
    /// <param name="user">The account, or <c>null</c> for everything on the server.</param>
    /// <returns>The titles.</returns>
    public IReadOnlyList<WheelTitle> GetTitles(User? user)
        => FindTitles(CreateQuery(user, BaseItemKind.Movie, BaseItemKind.Series));

    /// <summary>
    /// Gets the movies and TV shows an account has watched. As everywhere in Jellyfin, a series only
    /// counts once no episode is left to watch.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <returns>The ids, without dashes. Some may not be on the wheel.</returns>
    public IReadOnlySet<string> GetWatchedIds(User user)
    {
        var query = CreateQuery(user, BaseItemKind.Movie, BaseItemKind.Series);
        query.IsPlayed = true;
        return _libraryManager.GetItemIds(query).Select(id => id.ToString("N")).ToHashSet();
    }

    // Passing the user makes Jellyfin apply its library access and rating limits.
    private static InternalItemsQuery CreateQuery(User? user, params BaseItemKind[] kinds)
        => new(user)
        {
            IncludeItemTypes = kinds,
            Recursive = true,
            IsVirtualItem = false,
            DtoOptions = new DtoOptions(false) { EnableImages = true }
        };

    private static WheelTitle ToWheelTitle(BaseItem item)
    {
        var poster = item.GetImageInfo(ImageType.Primary, 0);
        var isSeries = item.GetBaseItemKind() == BaseItemKind.Series;
        return new WheelTitle(
            Id: item.Id.ToString("N"),
            Kind: item.GetBaseItemKind(),
            Name: item.Name,
            Year: item.ProductionYear,
            Minutes: item.RunTimeTicks is > 0 && !isSeries ? (int)(item.RunTimeTicks.Value / TimeSpan.TicksPerMinute) : null,
            Rating: string.IsNullOrWhiteSpace(item.CustomRating) ? item.OfficialRating : item.CustomRating,
            Genres: (item.Genres ?? []).Where(genre => !string.IsNullOrWhiteSpace(genre)).ToList(),
            Overview: Shorten(item.Overview),
            PosterTag: poster?.DateModified.Ticks.ToString("x", CultureInfo.InvariantCulture));
    }

    private static string? Shorten(string? text)
    {
        if (text is not { Length: > MaxOverviewLength })
        {
            return text;
        }

        // Characters outside the basic plane take two chars, which must not be separated.
        var length = MaxOverviewLength - 1;
        if (char.IsHighSurrogate(text[length - 1]))
        {
            length--;
        }

        return string.Concat(text.AsSpan(0, length).TrimEnd(), "…");
    }

    // This is the only place that applies the parental controls. Anything that shows, picks or plays
    // a title has to get it from GetWheel or GetCaptainsWheel.
    private List<WheelTitle> ApplyControls(User user, IReadOnlyList<WheelTitle> titles)
    {
        var everyone = _controlStore.Everyone;
        var own = _controlStore.GetRestrictions(user.Id);
        return titles.Where(title => !everyone.Blocks(title) && !own.Blocks(title)).ToList();
    }

    private List<WheelTitle> FindTitles(InternalItemsQuery query)
        => _libraryManager.GetItemList(query)
            .Where(item => !string.IsNullOrWhiteSpace(item.Name))
            .Select(ToWheelTitle)
            .ToList();
}
