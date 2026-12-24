using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.CaptainsWheel;

/// <summary>
/// The main plugin.
/// </summary>
public class Plugin : BasePlugin<BasePluginConfiguration>, IHasWebPages
{
    /// <summary>
    /// The name shown for the plugin, its home screen tile and its playlists.
    /// </summary>
    public const string DisplayName = "Captain's Wheel";

    /// <summary>
    /// Initializes a new instance of the <see cref="Plugin"/> class.
    /// </summary>
    /// <param name="applicationPaths">Instance of the <see cref="IApplicationPaths"/> interface.</param>
    /// <param name="xmlSerializer">Instance of the <see cref="IXmlSerializer"/> interface.</param>
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
    }

    /// <inheritdoc />
    public override string Name => DisplayName;

    /// <inheritdoc />
    public override string Description => "Spin a wheel to pick a movie or TV show.";

    /// <inheritdoc />
    public override Guid Id => Guid.Parse("7b0c0c64-5b0e-4a53-9d0c-6a1f0d3e92b1");

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages()
    {
        return
        [
            // The first page is the one that Jellyfin opens as the plugin's settings.
            new PluginPageInfo
            {
                Name = "CaptainsWheel",
                DisplayName = DisplayName,
                EmbeddedResourcePath = "dashboard/settings.html",
                EnableInMainMenu = true,
                MenuIcon = "casino"
            },

            // Its script, which settings.html refers to by this name
            new PluginPageInfo
            {
                Name = "CaptainsWheel.js",
                EmbeddedResourcePath = "dashboard/settings.js"
            }
        ];
    }
}
