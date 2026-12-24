using Jellyfin.Plugin.CaptainsWheel.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Jellyfin.Plugin.CaptainsWheel.HomeScreen;

/// <summary>
/// The parts of a request to Jellyfin's API that <see cref="TileFilter"/> needs.
/// </summary>
internal sealed class TileRequestContext
{
    private readonly ActionExecutingContext _context;

    private TileRequestContext(ActionExecutingContext context, Guid userId, ClientKind clientKind)
    {
        _context = context;
        UserId = userId;
        ClientKind = clientKind;
    }

    /// <summary>
    /// Gets the signed-in account.
    /// </summary>
    public Guid UserId { get; }

    /// <summary>
    /// Gets the kind of client that sent the request.
    /// </summary>
    public ClientKind ClientKind { get; }

    /// <summary>
    /// Creates the context for a request.
    /// </summary>
    /// <param name="context">The action context.</param>
    /// <returns>The context, or <c>null</c> if the request is not made by an account for itself.</returns>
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

    /// <summary>
    /// Gets an argument of the action.
    /// </summary>
    /// <param name="name">The name of the parameter.</param>
    /// <returns>The value, or <c>null</c> if it was not sent.</returns>
    public object? GetArgument(string name) => _context.ActionArguments.TryGetValue(name, out var value) ? value : null;

    /// <summary>
    /// Gets an argument of the action that is an id.
    /// </summary>
    /// <param name="name">The name of the parameter.</param>
    /// <returns>The id, or <c>null</c> if it was not sent or is empty.</returns>
    public Guid? GetId(string name) => GetArgument(name) is Guid id && id != Guid.Empty ? id : null;

    /// <summary>
    /// Responds in place of Jellyfin's own action, which is then not executed.
    /// </summary>
    /// <param name="value">The response.</param>
    public void Respond(object value) => _context.Result = new OkObjectResult(value);
}
