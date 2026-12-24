using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.CaptainsWheel.Spins;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Playlists;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;

// Changes the response of Jellyfin's own action.
using ResponseEditor = System.Func<object, System.Threading.Tasks.Task>;

namespace Jellyfin.Plugin.CaptainsWheel.HomeScreen;

/// <summary>
/// Adds the wheel to the home screen of each client and handles the requests that follow from it.
/// This is how the wheel reaches TV apps, which cannot open web pages.
/// </summary>
/// <remarks>
/// The filter runs for every request to Jellyfin's API. If it fails, the error is logged and
/// Jellyfin's own response is sent unchanged.
/// </remarks>
public sealed class TileFilter : IAsyncActionFilter
{
    private readonly TileService _tileService;
    private readonly SpinStore _spinStore;
    private readonly IUserManager _userManager;
    private readonly ILibraryManager _libraryManager;
    private readonly IDtoService _dtoService;
    private readonly ILogger<TileFilter> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TileFilter"/> class.
    /// </summary>
    /// <param name="tileService">Instance of the <see cref="TileService"/> class.</param>
    /// <param name="spinStore">Instance of the <see cref="SpinStore"/> class.</param>
    /// <param name="userManager">Instance of the <see cref="IUserManager"/> interface.</param>
    /// <param name="libraryManager">Instance of the <see cref="ILibraryManager"/> interface.</param>
    /// <param name="dtoService">Instance of the <see cref="IDtoService"/> interface.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{TileFilter}"/> interface.</param>
    public TileFilter(
        TileService tileService,
        SpinStore spinStore,
        IUserManager userManager,
        ILibraryManager libraryManager,
        IDtoService dtoService,
        ILogger<TileFilter> logger)
    {
        _tileService = tileService;
        _spinStore = spinStore;
        _userManager = userManager;
        _libraryManager = libraryManager;
        _dtoService = dtoService;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ResponseEditor? editResponse = null;
        try
        {
            editResponse = await HandleRequestAsync(context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling a Captain's Wheel request");
        }

        if (context.Result is not null)
        {
            return; // responded in place of Jellyfin
        }

        var executed = await next().ConfigureAwait(false);
        if (editResponse is null || executed.Result is not ObjectResult { Value: { } response })
        {
            return;
        }

        try
        {
            await editResponse(response).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding Captain's Wheel to a response");
        }
    }

    // The handlers run before Jellyfin's action. Each returns how to edit the response, or null
    // to leave it as it is. The names are those of Jellyfin's controllers and actions, where
    // "Legacy" marks older routes that some clients still use.
    private async Task<ResponseEditor?> HandleRequestAsync(ActionExecutingContext context)
    {
        if (context.ActionDescriptor is not ControllerActionDescriptor action)
        {
            return null;
        }

        Func<TileRequestContext, Task<ResponseEditor?>>? handler = (action.ControllerName, action.ActionName) switch
        {
            ("UserViews", "GetUserViews" or "GetUserViewsLegacy") => request => Task.FromResult(OnGetUserViews(request)),
            ("Playlists", "GetPlaylistItems") => request => OnGetItemsAsync(request, isPlaylistPage: true),
            ("Items", "GetItems" or "GetItemsByUserIdLegacy") => request => OnGetItemsAsync(request, isPlaylistPage: false),
            ("UserLibrary", "GetItem" or "GetItemLegacy") => OnGetSpinVideoAsync,
            ("Videos", "GetAdditionalPart") => OnGetAdditionalPartAsync,
            ("Library", "GetSimilarItems") => request => Task.FromResult(OnGetSimilarItems(request)),
            ("MediaInfo", "GetPlaybackInfo" or "GetPostedPlaybackInfo") => request => Task.FromResult(OnGetPlaybackInfo(request)),
            _ => null
        };

        return handler is not null && TileRequestContext.Create(context) is { } request && _tileService.IsEnabled
            ? await handler(request).ConfigureAwait(false)
            : null;
    }

    private ResponseEditor? OnGetUserViews(TileRequestContext request)
    {
        // With preset views the client asks for specific kinds of library, not for the home screen.
        if (request.ClientKind == ClientKind.Unknown
            || request.GetArgument("presetViews") is Array { Length: > 0 }
            || _userManager.GetUserById(request.UserId) is not { } user)
        {
            return null;
        }

        return response => AddTileAsync(response as QueryResult<BaseItemDto>, user, request.ClientKind);
    }

    private async Task AddTileAsync(QueryResult<BaseItemDto>? views, User user, ClientKind clientKind)
    {
        if (views is null || _spinStore.FindVideo(user.Id) is not { } video)
        {
            return;
        }

        var opensVideo = clientKind == ClientKind.MultiPart;
        BaseItem? item = opensVideo ? video : await _tileService.GetOrCreatePlaylistAsync(user).ConfigureAwait(false);
        if (item is null || !item.IsVisible(user))
        {
            return;
        }

        var options = new DtoOptions();
        options.Fields = [.. options.Fields, ItemFields.PrimaryImageAspectRatio, ItemFields.DisplayPreferencesId];
        var tile = _dtoService.GetBaseItemDto(item, options, user);
        if (opensVideo)
        {
            WheelItemPresenter.PresentAsMultiPartMovie(tile);
        }

        // Clients add a "Recently added" row for every view, except for views of these types.
        tile.CollectionType = clientKind switch
        {
            ClientKind.MultiPart => CollectionType.playlists,
            ClientKind.Roku => CollectionType.boxsets,
            _ => null
        };

        views.Items = [.. views.Items, tile];
        views.TotalRecordCount = views.Items.Count;
    }

    private async Task<ResponseEditor?> OnGetItemsAsync(TileRequestContext request, bool isPlaylistPage)
    {
        if (_tileService.GetPlaylistId(request.UserId) is not { } playlistId)
        {
            return null;
        }

        if ((request.GetId("playlistId") ?? request.GetId("parentId")) != playlistId)
        {
            // The account also uses a client that needs the playlist. Hide it in the others.
            return request.ClientKind == ClientKind.MultiPart
                ? response => RemoveItem(response as QueryResult<BaseItemDto>, playlistId)
                : null;
        }

        if (_userManager.GetUserById(request.UserId) is not { } user
            || _libraryManager.GetItemById(playlistId) is not Playlist playlist)
        {
            return null;
        }

        var isFirstPage = request.GetArgument("startIndex") is null or 0;
        var isForPlayback = !isPlaylistPage && IsPlaybackQuery(request);
        await _tileService.UpdatePlaylistAsync(user, playlist, isOpening: isFirstPage && !isForPlayback).ConfigureAwait(false);
        return isForPlayback || playlist.LinkedChildren.Length < 2
            ? null
            : response => HideWinner(response as QueryResult<BaseItemDto>);
    }

    // The Android TV app and the web client's player use the same action to get the items to play
    // as to get the items to show. These arguments tell them apart.
    private static bool IsPlaybackQuery(TileRequestContext request)
        => request.GetArgument("isMissing") is false
            || (request.GetArgument("sortBy") is ItemSortBy[] sortBy && sortBy.Contains(ItemSortBy.Random))
            || request.GetArgument("excludeLocationTypes") is Array { Length: > 0 };

    private static Task RemoveItem(QueryResult<BaseItemDto>? result, Guid itemId)
    {
        if (result is not null && result.Items.Any(item => item.Id == itemId))
        {
            result.Items = result.Items.Where(item => item.Id != itemId).ToList();
            result.TotalRecordCount = Math.Max(0, result.TotalRecordCount - 1);
        }

        return Task.CompletedTask;
    }

    private static Task HideWinner(QueryResult<BaseItemDto>? result)
    {
        if (result is { Items: { Count: 2 } items })
        {
            items[0].Name = "Spin the wheel";
            WheelItemPresenter.HideIdentity(items[1]);
        }

        return Task.CompletedTask;
    }

    private async Task<ResponseEditor?> OnGetSpinVideoAsync(TileRequestContext request)
    {
        if (GetOwnerOfRequestedSpin(request) is not { } user || request.ClientKind != ClientKind.MultiPart)
        {
            return null;
        }

        await _spinStore.GetCurrentAsync(user, isOpening: true).ConfigureAwait(false);
        return response =>
        {
            if (response is BaseItemDto item)
            {
                WheelItemPresenter.PresentAsMultiPartMovie(item);
            }

            return Task.CompletedTask;
        };
    }

    private async Task<ResponseEditor?> OnGetAdditionalPartAsync(TileRequestContext request)
    {
        if (GetOwnerOfRequestedSpin(request) is not { } user)
        {
            return null;
        }

        var spin = await _spinStore.GetCurrentAsync(user, isOpening: true).ConfigureAwait(false);
        if (spin is not null && _libraryManager.GetItemById(spin.MovieId) is { } movie)
        {
            var part = _dtoService.GetBaseItemDto(movie, new DtoOptions(), user);
            WheelItemPresenter.HideIdentity(part);
            request.Respond(new QueryResult<BaseItemDto>([part]));
        }

        return null;
    }

    private ResponseEditor? OnGetSimilarItems(TileRequestContext request)
    {
        if (GetOwnerOfRequestedSpin(request) is not null)
        {
            request.Respond(new QueryResult<BaseItemDto>()); // nothing is similar to a wheel
        }

        return null;
    }

    private ResponseEditor? OnGetPlaybackInfo(TileRequestContext request)
    {
        if (GetOwnerOfRequestedSpin(request) is { } user)
        {
            _spinStore.MarkStarted(user.Id);
        }

        return null;
    }

    // The account, if the request is about its own spin video. Null for all other items.
    private User? GetOwnerOfRequestedSpin(TileRequestContext request)
        => request.GetId("itemId") is { } itemId && _spinStore.IsSpinVideo(request.UserId, itemId)
            ? _userManager.GetUserById(request.UserId)
            : null;
}
