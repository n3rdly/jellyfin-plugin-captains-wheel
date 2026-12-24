using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.CaptainsWheel.Api.Models;
using Jellyfin.Plugin.CaptainsWheel.HomeScreen;
using Jellyfin.Plugin.CaptainsWheel.ParentalControls;
using Jellyfin.Plugin.CaptainsWheel.Titles;
using MediaBrowser.Common.Api;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CaptainsWheel.Api;

/// <summary>
/// Serves the plugin's settings in the Dashboard: the parental controls and the home screen tile.
/// Only administrators have access.
/// </summary>
[Authorize(Policy = Policies.RequiresElevation)]
public class WheelSettingsController : WheelControllerBase
{
    private const int MaxRequestSize = 4 * 1024;

    // Has to fit a long list of blocked genres.
    private const int MaxRestrictionsRequestSize = 128 * 1024;

    private readonly WheelLibrary _wheelLibrary;
    private readonly ControlStore _controlStore;
    private readonly TileService _tileService;
    private readonly ILogger<WheelSettingsController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="WheelSettingsController"/> class.
    /// </summary>
    /// <param name="userManager">Instance of the <see cref="IUserManager"/> interface.</param>
    /// <param name="wheelLibrary">Instance of the <see cref="WheelLibrary"/> class.</param>
    /// <param name="controlStore">Instance of the <see cref="ControlStore"/> class.</param>
    /// <param name="tileService">Instance of the <see cref="TileService"/> class.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{WheelSettingsController}"/> interface.</param>
    public WheelSettingsController(
        IUserManager userManager,
        WheelLibrary wheelLibrary,
        ControlStore controlStore,
        TileService tileService,
        ILogger<WheelSettingsController> logger)
        : base(userManager)
    {
        _wheelLibrary = wheelLibrary;
        _controlStore = controlStore;
        _tileService = tileService;
        _logger = logger;
    }

    /// <summary>
    /// Gets the settings that apply to the whole server, and the accounts that can be restricted.
    /// </summary>
    /// <returns>The settings.</returns>
    [HttpGet("Settings")]
    public IActionResult GetSettings()
        => UncachedJson(new
        {
            isTileEnabled = _tileService.IsEnabled,
            accounts = UserManager.GetUsers()
                .OrderBy(user => user.Username, StringComparer.CurrentCultureIgnoreCase)
                .Select(user => new { id = user.Id, name = user.Username })
        });

    /// <summary>
    /// Gets the restrictions of an account or of everyone.
    /// </summary>
    /// <param name="userId">The account, or <c>null</c> for everyone.</param>
    /// <returns>The restrictions.</returns>
    [HttpGet("Restrictions")]
    [HttpGet("Restrictions/{userId:guid}")]
    public IActionResult GetRestrictions(Guid? userId)
        => TryFindAccount(userId, out var account) ? UncachedJson(DescribeRestrictions(account)) : NotFound();

    /// <summary>
    /// Sets the restrictions of an account or of everyone.
    /// </summary>
    /// <param name="userId">The account, or <c>null</c> for everyone.</param>
    /// <param name="request">The request.</param>
    /// <returns>The new restrictions.</returns>
    [HttpPut("Restrictions")]
    [HttpPut("Restrictions/{userId:guid}")]
    [RequestSizeLimit(MaxRestrictionsRequestSize)]
    public IActionResult SaveRestrictions(Guid? userId, [FromBody] RestrictionsRequest request)
    {
        if (!TryFindAccount(userId, out var account))
        {
            return NotFound();
        }

        var restrictions = new Restrictions(request.BlockedGenres, request.BlockedRatings);
        if (account is null)
        {
            _controlStore.SetEveryone(restrictions);
        }
        else
        {
            _controlStore.SetRestrictions(account.Id, restrictions);
        }

        _logger.LogInformation(
            "Captain's Wheel restrictions of {Account} saved by {User}",
            account?.Username ?? "everyone",
            GetRequesterName());

        // Spins that were prepared earlier may show movies that are blocked now.
        _tileService.PrepareInBackground(account?.Id);
        return UncachedJson(DescribeRestrictions(account));
    }

    /// <summary>
    /// Turns the home screen tile on or off for all accounts.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>Status 204 if it was changed.</returns>
    [HttpPut("HomeScreenTile")]
    [RequestSizeLimit(MaxRequestSize)]
    public async Task<IActionResult> SetHomeScreenTile([FromBody] HomeScreenTileRequest request)
    {
        // Not tied to the request: closing the page halfway must not leave half the tiles.
        await _tileService.SetEnabledAsync(request.Enabled, CancellationToken.None).ConfigureAwait(false);
        _logger.LogInformation("Captain's Wheel tile turned {State} by {User}", request.Enabled ? "on" : "off", GetRequesterName());
        return NoContent();
    }

    // One entry for every genre or rating. Blocked ones are listed even if no title has them
    // anymore, so that they can be unblocked. "Without a genre" or "without a rating" is last.
    private static IEnumerable<object> DescribeNames(
        IEnumerable<string> titleNames,
        IReadOnlyList<string> blocked,
        IReadOnlyList<string> blockedForEveryone)
        => titleNames.Select(name => (Name: name.Trim(), Count: 1))
            .Concat(blocked.Concat(blockedForEveryone).Select(name => (Name: name.Trim(), Count: 0)))
            .GroupBy(entry => Restrictions.Normalize(entry.Name))
            .OrderBy(group => group.Key.Length == 0)
            .ThenBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new
            {
                name = group.First().Name,
                titleCount = group.Sum(entry => entry.Count),
                isBlocked = Restrictions.Contains(blocked, group.Key),
                isBlockedForEveryone = Restrictions.Contains(blockedForEveryone, group.Key)
            });

    // Returns false if there is no such account. Without an id everyone is meant, and the account
    // is null.
    private bool TryFindAccount(Guid? userId, out User? account)
    {
        account = null;
        if (userId is not { } id)
        {
            return true;
        }

        // IUserManager throws if the id is empty.
        account = id == Guid.Empty ? null : UserManager.GetUserById(id);
        return account is not null;
    }

    private string GetRequesterName() => GetRequestingUser()?.Username ?? "an API key";

    private object DescribeRestrictions(User? account)
    {
        var everyone = _controlStore.Everyone;
        var own = account is null ? everyone : _controlStore.GetRestrictions(account.Id);
        var inherited = account is null ? Restrictions.None : everyone;
        var titles = _wheelLibrary.GetTitles(account);

        var genres = titles.SelectMany(title => title.Genres.Count == 0
            ? [string.Empty]
            : title.Genres.DistinctBy(Restrictions.Normalize));
        var ratings = titles.Select(title => title.Rating ?? string.Empty);
        return new
        {
            genres = DescribeNames(genres, own.BlockedGenres, inherited.BlockedGenres),
            ratings = DescribeNames(ratings, own.BlockedRatings, inherited.BlockedRatings),
            titleCount = titles.Count,
            wheelCount = titles.Count(title => !everyone.Blocks(title) && !own.Blocks(title))
        };
    }
}
