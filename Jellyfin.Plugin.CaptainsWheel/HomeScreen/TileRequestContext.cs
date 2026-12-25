using Jellyfin.Plugin.CaptainsWheel.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Jellyfin.Plugin.CaptainsWheel.HomeScreen;

internal sealed class TileRequestContext
{
    private readonly ActionExecutingContext _context;

    private TileRequestContext(ActionExecutingContext context, Guid userId, ClientKind clientKind)
    {
        _context = context;
        UserId = userId;
        ClientKind = clientKind;
    }

    public Guid UserId { get; }

    public ClientKind ClientKind { get; }

    // Returns null if the request isn't made by an account for itself.
    public static TileRequestContext? Create(ActionExecutingContext context)
    {
        var principal = context.HttpContext.User;
        if (principal.GetUserId() is not { } userId)
        {
            return null;
        }

        var request = new TileRequestContext(context, userId, ClientKinds.FromName(principal.GetClientName()));

        // Administrators can request the home screen of another account.
        return request.GetId("userId") is { } requestedUserId && requestedUserId != userId ? null : request;
    }

    public object? GetArgument(string name) => _context.ActionArguments.TryGetValue(name, out var value) ? value : null;

    public Guid? GetId(string name) => GetArgument(name) is Guid id && id != Guid.Empty ? id : null;

    // Jellyfin's own action doesn't run after this.
    public void Respond(object value) => _context.Result = new OkObjectResult(value);
}
