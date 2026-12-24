using Jellyfin.Plugin.CaptainsWheel.HomeScreen;
using Jellyfin.Plugin.CaptainsWheel.ParentalControls;
using Jellyfin.Plugin.CaptainsWheel.Spins;
using Jellyfin.Plugin.CaptainsWheel.Titles;
using Jellyfin.Plugin.CaptainsWheel.WebClient;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.CaptainsWheel;

/// <summary>
/// Registers the plugin's services with Jellyfin.
/// </summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        // Singletons, because they hold state that all requests share.
        serviceCollection.AddSingleton<ControlStore>();
        serviceCollection.AddSingleton<WheelLibrary>();
        serviceCollection.AddSingleton<EpisodeFinder>();
        serviceCollection.AddSingleton<SpinVideoItems>();
        serviceCollection.AddSingleton<SpinProducer>();
        serviceCollection.AddSingleton<SpinStore>();
        serviceCollection.AddSingleton<TileStateStore>();
        serviceCollection.AddSingleton<TileService>();

        serviceCollection.AddSingleton<TileFilter>();
        serviceCollection.Configure<MvcOptions>(options => options.Filters.AddService<TileFilter>());
        serviceCollection.AddSingleton<IStartupFilter, WebClientInjector>();
    }
}
