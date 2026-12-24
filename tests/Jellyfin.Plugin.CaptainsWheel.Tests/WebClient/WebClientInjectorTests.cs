using System.Text;
using System.Text.Json.Nodes;
using Jellyfin.Plugin.CaptainsWheel.WebClient;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.WebClient;

public class WebClientInjectorTests
{
    private const string Html = "<html><head><title>Jellyfin</title></head><body></body></html>";

    private readonly Mock<ILogger<WebClientInjector>> _logger = new();

    [Theory]
    [InlineData("", "/web/")]
    [InlineData("", "/web/index.html")]
    [InlineData("/jellyfin", "/jellyfin/web/index.html")]
    public async Task HandleRequest_EntryPage_GetsTagsBeforeTheEndOfTheHead(string baseUrl, string path)
    {
        var context = CreateContext(path);
        context.Request.Headers.AcceptEncoding = "gzip";
        context.Request.Headers.IfNoneMatch = "\"old\"";

        var body = await HandleAsync(baseUrl, context, Html);

        Assert.Contains("<script defer src=\"../CaptainsWheel/home.js\"></script></head>", body, StringComparison.Ordinal);
        Assert.Equal(Encoding.UTF8.GetByteCount(body), context.Response.ContentLength);
        Assert.False(context.Request.Headers.ContainsKey("Accept-Encoding"));
        Assert.False(context.Request.Headers.ContainsKey("If-None-Match"));
        Assert.False(context.Response.Headers.ContainsKey("ETag"));
    }

    [Theory]
    [InlineData("GET", "/web/main.js")]
    [InlineData("GET", "/other/web/index.html")]
    [InlineData("POST", "/web/index.html")]
    public async Task HandleRequest_OtherRequests_AreNotTouched(string method, string path)
    {
        var context = CreateContext(path);
        context.Request.Method = method;

        Assert.Equal(Html, await HandleAsync(string.Empty, context, Html));
        Assert.True(context.Response.Headers.ContainsKey("ETag"));
    }

    [Fact]
    public async Task HandleRequest_ErrorResponse_IsNotTouched()
    {
        var context = CreateContext("/web/index.html");

        Assert.Equal(Html, await HandleAsync(string.Empty, context, Html, StatusCodes.Status404NotFound));
    }

    // Jellyfin's web client has to load whatever happens to the plugin.
    [Fact]
    public async Task HandleRequest_FailingRewrite_SendsTheOriginalAndLogsIt()
    {
        const string Config = """{"menuLinks":[]}""";
        var context = CreateContext("/web/config.json");

        // TileService is not registered, so resolving it fails.
        var body = await HandleAsync(string.Empty, context, Config);

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Config), JsonNode.Parse(body)));
        Assert.Contains(_logger.Invocations, invocation => invocation.Arguments[0] is LogLevel.Error);
    }

    private static DefaultHttpContext CreateContext(string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        return context;
    }

    private async Task<string> HandleAsync(string baseUrl, HttpContext context, string response, int statusCode = StatusCodes.Status200OK)
    {
        var configurationManager = new Mock<IServerConfigurationManager>();
        configurationManager.Setup(manager => manager.GetConfiguration("network")).Returns(new NetworkConfiguration { BaseUrl = baseUrl });
        await using var services = new ServiceCollection().BuildServiceProvider();
        var injector = new WebClientInjector(configurationManager.Object, services, _logger.Object);

        await injector.HandleRequestAsync(context, async next =>
        {
            next.Response.StatusCode = statusCode;
            next.Response.Headers.ETag = "\"file\"";
            await next.Response.WriteAsync(response);
        });

        return Encoding.UTF8.GetString(((MemoryStream)context.Response.Body).ToArray());
    }
}
