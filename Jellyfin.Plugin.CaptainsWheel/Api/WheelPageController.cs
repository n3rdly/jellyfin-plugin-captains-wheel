using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.CaptainsWheel.Api;

/// <summary>
/// Serves the wheel's page. It is public because it contains no data: the page requests that
/// separately, as the signed-in account.
/// </summary>
[AllowAnonymous]
public class WheelPageController : WheelControllerBase
{
    // Trusted Types make the browser refuse any attempt to turn a string into HTML, so a movie
    // title could not run a script even if the page had a bug.
    private const string ContentSecurityPolicy =
        "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; font-src 'self'; "
        + "connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'self'; "
        + "require-trusted-types-for 'script'; trusted-types 'none'";

    /// <summary>
    /// Initializes a new instance of the <see cref="WheelPageController"/> class.
    /// </summary>
    /// <param name="userManager">Instance of the <see cref="IUserManager"/> interface.</param>
    public WheelPageController(IUserManager userManager)
        : base(userManager)
    {
    }

    /// <summary>
    /// Gets the page.
    /// </summary>
    /// <returns>The page.</returns>
    [HttpGet]
    public IActionResult GetPage()
    {
        // The page uses relative links, which would break if the address ended with a slash.
        return Request.Path.Value!.EndsWith('/')
            ? LocalRedirect(Request.PathBase + "/CaptainsWheel")
            : GetAsset("index.html");
    }

    /// <summary>
    /// Gets a static file of the page.
    /// </summary>
    /// <param name="fileName">The file name.</param>
    /// <returns>The file.</returns>
    [HttpGet("{fileName:regex(^[[a-z0-9]]+\\.[[a-z0-9]]+$)}")]
    public IActionResult GetAsset(string fileName)
    {
        if (WebAssets.Find(fileName) is not { } asset)
        {
            return NotFound();
        }

        var headers = Response.Headers;
        headers.ContentSecurityPolicy = ContentSecurityPolicy;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "SAMEORIGIN";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
        return Revalidated(asset.Content, asset.ContentType, asset.EntityTag);
    }
}
