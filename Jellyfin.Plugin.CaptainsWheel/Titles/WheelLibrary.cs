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
    private readonly IUserDataManager _userDataManager;
    private readonly ControlStore _controlStore;

    /// <summary>
    /// Initializes a new instance of the <see cref="WheelLibrary"/> class.
    /// </summary>
    /// <param name="libraryManager">Instance of the <see cref="ILibraryManager"/> interface.</param>
    /// <param name="userDataManager">Instance of the <see cref="IUserDataManager"/> interface.</param>
    /// <param name="controlStore">Instance of the <see cref="ControlStore"/> class.</param>
    public WheelLibrary(ILibraryManager libraryManager, IUserDataManager userDataManager, ControlStore controlStore)
    {
        _libraryManager = libraryManager;
        _userDataManager = userDataManager;
        _controlStore = controlStore;
    }

    /// <summary>
    /// Gets the movies and TV shows on an account's wheel.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <returns>The titles.</returns>
    public IReadOnlyList<WheelTitle> GetWheel(User user) => ApplyControls(user, GetTitles(user));

    /// <summary>
    /// Gets a single title, if it is on an account's wheel. Unlike <see cref="GetWheel"/>, this does
    /// not read the whole library.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <param name="titleId">The id of the movie or series.</param>
    /// <returns>The title, or <c>null</c> if it is not on the wheel.</returns>
    public WheelTitle? GetWheelTitle(User user, Guid titleId)
    {
        // Not a query for the id, because Jellyfin doesn't check the access to libraries for those.
        if (_libraryManager.GetItemById(titleId) is not { IsVirtualItem: false } item
            || item.GetBaseItemKind() is not (BaseItemKind.Movie or BaseItemKind.Series)
            || string.IsNullOrWhiteSpace(item.Name)
            || !item.IsVisibleStandalone(user))
        {
            return null;
        }

        return ApplyControls(user, [ToWheelTitle(item)]).FirstOrDefault();
    }

    /// <summary>
    /// Gets only the movies on an account's wheel. TV apps use these, because their wheel is a
    /// video that plays right before the movie.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <returns>The movies.</returns>
    public IReadOnlyList<WheelTitle> GetMovieWheel(User user)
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
        return FindIds(query);
    }

    /// <summary>
    /// Gets the libraries an account can open in Jellyfin, with the movies and TV shows in them.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <returns>The libraries. Some may have nothing that is on the wheel.</returns>
    public IReadOnlyList<LibraryContents> GetLibraries(User user)
        => _libraryManager.GetUserRootFolder()
            .GetChildren(user, true)
            .OfType<CollectionFolder>()
            .Where(library => library.PhysicalFolderIds.Length > 0) // without folders, the query would find everything
            .Select(library => new LibraryContents(library.Name, GetIdsIn(library, user)))
            .ToList();

    /// <summary>
    /// Gets how far an account has watched a title that it has not finished.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <param name="title">The title.</param>
    /// <returns>The position in ticks, or 0 to start at the beginning.</returns>
    public long GetPositionTicks(User user, WheelTitle title)
        => _libraryManager.GetItemById(Guid.Parse(title.Id)) is { } item ? _userDataManager.GetPositionTicks(user, item) : 0;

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
    // a title has to get it from GetWheel, GetWheelTitle or GetMovieWheel.
    private List<WheelTitle> ApplyControls(User user, IReadOnlyList<WheelTitle> titles)
    {
        var everyone = _controlStore.Everyone;
        var own = _controlStore.GetRestrictions(user.Id);
        return titles.Where(title => !everyone.Blocks(title) && !own.Blocks(title)).ToList();
    }

    // Jellyfin finds the contents of a library in the same way: by the folders it consists of.
    private HashSet<string> GetIdsIn(CollectionFolder library, User user)
    {
        var query = CreateQuery(user, BaseItemKind.Movie, BaseItemKind.Series);
        query.TopParentIds = library.PhysicalFolderIds;
        return FindIds(query);
    }

    private HashSet<string> FindIds(InternalItemsQuery query)
        => _libraryManager.GetItemIds(query).Select(id => id.ToString("N")).ToHashSet();

    private List<WheelTitle> FindTitles(InternalItemsQuery query)
        => _libraryManager.GetItemList(query)
            .Where(item => !string.IsNullOrWhiteSpace(item.Name))
            .Select(ToWheelTitle)
            .ToList();
}
