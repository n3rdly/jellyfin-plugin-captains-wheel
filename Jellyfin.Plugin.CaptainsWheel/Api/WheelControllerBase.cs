using System.Text.Json;
using System.Text.Json.Serialization;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.CaptainsWheel.Api;

/// <summary>
/// Base class for the plugin's controllers. Every action requires a signed-in account unless
/// it says otherwise.
/// </summary>
[ApiController]
[Route("CaptainsWheel")]
[Authorize]
[ApiExplorerSettings(IgnoreApi = true)]
public abstract class WheelControllerBase : ControllerBase
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>
    /// Initializes a new instance of the <see cref="WheelControllerBase"/> class.
    /// </summary>
    /// <param name="userManager">Instance of the <see cref="IUserManager"/> interface.</param>
    protected WheelControllerBase(IUserManager userManager)
    {
        UserManager = userManager;
    }

    /// <summary>
    /// Gets the <see cref="IUserManager"/>.
    /// </summary>
    protected IUserManager UserManager { get; }

    /// <summary>
    /// Serializes a value in the format the page expects.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The JSON.</returns>
    protected static byte[] SerializeJson(object value) => JsonSerializer.SerializeToUtf8Bytes(value, _jsonOptions);

    /// <summary>
    /// Gets the account that sent the request.
    /// </summary>
    /// <returns>The account, or <c>null</c> if an API key was used.</returns>
    protected User? GetRequestingUser() => User.GetUserId() is { } id ? UserManager.GetUserById(id) : null;

    /// <summary>
    /// Returns JSON that must not be cached.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The result.</returns>
    protected IActionResult UncachedJson(object value)
    {
        Response.Headers.CacheControl = "no-store";
        return File(SerializeJson(value), "application/json");
    }

    /// <summary>
    /// Returns content that the browser may cache but has to revalidate every time, or status
    /// 304 if the browser's copy is still current.
    /// </summary>
    /// <param name="content">The content.</param>
    /// <param name="contentType">The MIME type.</param>
    /// <param name="entityTag">The entity tag.</param>
    /// <returns>The result.</returns>
    protected IActionResult Revalidated(byte[] content, string contentType, string entityTag)
    {
        Response.Headers.CacheControl = "private, no-cache";
        Response.Headers.ETag = entityTag;
        return Request.Headers.IfNoneMatch == entityTag
            ? StatusCode(StatusCodes.Status304NotModified)
            : File(content, contentType);
    }
}
