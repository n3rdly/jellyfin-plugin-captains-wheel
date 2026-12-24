using System.Text;
using System.Text.Json.Nodes;
using Jellyfin.Plugin.CaptainsWheel.HomeScreen;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CaptainsWheel.WebClient;

/// <summary>
/// Adds the wheel to Jellyfin's web client, which the phone and desktop apps show as well.
/// </summary>
/// <remarks>
/// Only the responses are changed, never the files on disk, so updating Jellyfin or removing the
/// plugin leaves nothing behind. As a startup filter this wraps the whole pipeline, so changes
/// made by other plugins and themes are kept.
/// </remarks>
public class WebClientInjector : IStartupFilter
{
    // Relative to /web/, so that they work with any base URL.
    private const string Tags =
        "<link rel=\"stylesheet\" href=\"../CaptainsWheel/home.css\">"
        + "<script defer src=\"../CaptainsWheel/home.js\"></script>";

    // With any of these, the response could be compressed, partial or empty.
    private static readonly string[] _headersPreventingFullResponse =
        ["Accept-Encoding", "If-None-Match", "If-Modified-Since", "Range"];

    private readonly IServerConfigurationManager _serverConfigurationManager;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<WebClientInjector> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="WebClientInjector"/> class.
    /// </summary>
    /// <param name="serverConfigurationManager">Instance of the <see cref="IServerConfigurationManager"/> interface.</param>
    /// <param name="serviceProvider">
    /// Instance of the <see cref="IServiceProvider"/> interface. <see cref="TileService"/> is only
    /// resolved when needed, because an error while creating it here would keep Jellyfin from starting.
    /// </param>
    /// <param name="logger">Instance of the <see cref="ILogger{WebClientInjector}"/> interface.</param>
    public WebClientInjector(
        IServerConfigurationManager serverConfigurationManager,
        IServiceProvider serviceProvider,
        ILogger<WebClientInjector> logger)
    {
        _serverConfigurationManager = serverConfigurationManager;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        => app =>
        {
            app.Use(HandleRequestAsync);
            next(app);
        };

    /// <summary>
    /// Handles a request, changing the response if it is for one of the web client's entry points.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <param name="next">The rest of the pipeline.</param>
    /// <returns>A task representing the request.</returns>
    internal Task HandleRequestAsync(HttpContext context, RequestDelegate next)
    {
        if (!HttpMethods.IsGet(context.Request.Method))
        {
            return next(context);
        }

        var webRoot = _serverConfigurationManager.GetNetworkConfiguration().BaseUrl + "/web/";
        var path = context.Request.Path;
        if (path.Equals(webRoot, StringComparison.OrdinalIgnoreCase)
            || path.Equals(webRoot + "index.html", StringComparison.OrdinalIgnoreCase))
        {
            return RewriteResponseAsync(context, next, AddTags);
        }

        return path.Equals(webRoot + "config.json", StringComparison.OrdinalIgnoreCase)
            ? RewriteResponseAsync(context, next, AddMenuLink)
            : next(context);
    }

    // The rewriters return null to leave the content as it is.
    private static string? AddTags(string html)
    {
        var headEnd = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
        return headEnd < 0 || html.Contains(Tags, StringComparison.Ordinal) ? null : html.Insert(headEnd, Tags);
    }

    // The web client gets the wheel from the home screen tile. The link replaces that if tiles
    // are turned off.
    private string? AddMenuLink(string json)
    {
        if (_serviceProvider.GetRequiredService<TileService>().IsEnabled
            || JsonNode.Parse(json) is not JsonObject settings)
        {
            return null;
        }

        if (settings["menuLinks"] is not JsonArray links)
        {
            settings["menuLinks"] = links = [];
        }

        var url = _serverConfigurationManager.GetNetworkConfiguration().BaseUrl + "/CaptainsWheel";
        var isPresent = links.Any(link => link is JsonObject entry && string.Equals(entry["url"]?.ToString(), url, StringComparison.Ordinal));
        if (!isPresent)
        {
            links.Add(new JsonObject { ["name"] = Plugin.DisplayName, ["url"] = url, ["icon"] = "casino" });
        }

        return settings.ToJsonString();
    }

    private static async Task<byte[]> CaptureBodyAsync(HttpContext context, RequestDelegate next)
    {
        var originalBody = context.Response.Body;
        using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await next(context).ConfigureAwait(false);
        }
        finally
        {
            context.Response.Body = originalBody;
        }

        return buffer.ToArray();
    }

    private async Task RewriteResponseAsync(HttpContext context, RequestDelegate next, Func<string, string?> rewrite)
    {
        foreach (var header in _headersPreventingFullResponse)
        {
            context.Request.Headers.Remove(header);
        }

        var response = context.Response;
        var content = await CaptureBodyAsync(context, next).ConfigureAwait(false);
        if (response.StatusCode == StatusCodes.Status200OK
            && response.Headers.ContentEncoding.Count == 0
            && TryRewrite(content, rewrite) is { } rewritten)
        {
            content = rewritten;

            // These describe the file on disk.
            response.Headers.Remove("ETag");
            response.Headers.Remove("Last-Modified");
            response.Headers.CacheControl = "no-cache";
        }

        if (content.Length > 0)
        {
            response.ContentLength = content.Length;
            await response.Body.WriteAsync(content, context.RequestAborted).ConfigureAwait(false);
        }
    }

    // Whatever goes wrong here, Jellyfin's web client still has to load.
    private byte[]? TryRewrite(byte[] content, Func<string, string?> rewrite)
    {
        try
        {
            return rewrite(Encoding.UTF8.GetString(content)) is { } rewritten ? Encoding.UTF8.GetBytes(rewritten) : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not add Captain's Wheel to the web client");
            return null;
        }
    }
}
