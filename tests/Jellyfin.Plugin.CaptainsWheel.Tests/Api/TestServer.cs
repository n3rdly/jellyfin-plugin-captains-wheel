using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Jellyfin.Data;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using MediaBrowser.Common.Api;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.Api;

/// <summary>
/// A web server with the plugin and <see cref="JellyfinMocks"/>, for tests of complete requests.
/// </summary>
internal sealed class TestServer : IAsyncDisposable
{
    private readonly WebApplication _application;
    private readonly HttpClient _client;

    private TestServer(JellyfinMocks jellyfin, WebApplication application)
    {
        Jellyfin = jellyfin;
        _application = application;
        _client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(application.Urls.Single()) };
    }

    public JellyfinMocks Jellyfin { get; }

    public IServiceProvider Services => _application.Services;

    public static async Task<TestServer> StartAsync()
    {
        var jellyfin = new JellyfinMocks();
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0"); // any free port
        builder.Logging.ClearProviders(); // the console, which would log every request
        jellyfin.Register(builder.Services);
        builder.Services.AddControllers()
            .AddJsonOptions(options => options.JsonSerializerOptions.PropertyNamingPolicy = null) // as in Jellyfin
            .AddApplicationPart(typeof(Plugin).Assembly)
            .AddApplicationPart(typeof(TestServer).Assembly);
        builder.Services.AddAuthentication(HeaderAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, HeaderAuthenticationHandler>(HeaderAuthenticationHandler.SchemeName, null);
        builder.Services.AddAuthorization(options => options.AddPolicy( // as in Jellyfin
            Policies.RequiresElevation,
            policy => policy.RequireClaim(ClaimTypes.Role, HeaderAuthenticationHandler.AdministratorRole)));

        var application = builder.Build();
        application.MapControllers();
        await application.StartAsync();
        return new TestServer(jellyfin, application);
    }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, User? user = null, object? body = null, string client = "Jellyfin Web")
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        if (user is not null)
        {
            request.Headers.Add(HeaderAuthenticationHandler.UserHeader, user.Id.ToString());
            request.Headers.Add(HeaderAuthenticationHandler.ClientHeader, client);
            request.Headers.Add(HeaderAuthenticationHandler.RoleHeader, user.HasPermission(PermissionKind.IsAdministrator) ? HeaderAuthenticationHandler.AdministratorRole : "User");
        }

        return await _client.SendAsync(request);
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _application.DisposeAsync();
        Jellyfin.Dispose();
    }

    /// <summary>
    /// Signs in whoever the headers name, with the claims Jellyfin uses.
    /// </summary>
    private sealed class HeaderAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public const string SchemeName = "Test";
        public const string UserHeader = "Test-User";
        public const string ClientHeader = "Test-Client";
        public const string RoleHeader = "Test-Role";
        public const string AdministratorRole = "Administrator";

        public HeaderAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(UserHeader, out var userId))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new[]
            {
                new Claim("Jellyfin-UserId", userId.ToString()),
                new Claim("Jellyfin-Client", Request.Headers[ClientHeader].ToString()),
                new Claim(ClaimTypes.Role, Request.Headers[RoleHeader].ToString())
            };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
        }
    }
}
