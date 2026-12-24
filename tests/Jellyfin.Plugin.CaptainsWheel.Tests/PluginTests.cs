using System.Text.RegularExpressions;
using MediaBrowser.Model.Serialization;
using Moq;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests;

public sealed class PluginTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    // Jellyfin only finds out when somebody opens the settings, and then shows an empty page.
    [Fact]
    public void GetPages_SettingsPageAndItsScript_AreFound()
    {
        var pages = new Plugin(_folder.ApplicationPaths, Mock.Of<IXmlSerializer>()).GetPages().ToList();

        Assert.All(pages, page => Assert.NotNull(typeof(Plugin).Assembly.GetManifestResourceInfo(page.EmbeddedResourcePath)));
        Assert.True(pages[0].EnableInMainMenu);

        using var reader = new StreamReader(typeof(Plugin).Assembly.GetManifestResourceStream(pages[0].EmbeddedResourcePath)!);
        var script = Regex.Match(reader.ReadToEnd(), "data-controller=\"__plugin/(?<name>[^\"]+)\"").Groups["name"].Value;
        Assert.EndsWith(".js", Assert.Single(pages, page => page.Name == script).EmbeddedResourcePath, StringComparison.Ordinal);
    }
}
