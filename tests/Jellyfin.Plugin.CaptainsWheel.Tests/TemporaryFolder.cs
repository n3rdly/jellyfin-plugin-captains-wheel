using MediaBrowser.Common.Configuration;
using Moq;

namespace Jellyfin.Plugin.CaptainsWheel.Tests;

/// <summary>
/// A folder that takes the place of Jellyfin's data folder during a test.
/// </summary>
internal sealed class TemporaryFolder : IDisposable
{
    public TemporaryFolder()
    {
        Path = Directory.CreateTempSubdirectory("captains-wheel-tests-").FullName;
    }

    public string Path { get; }

    public IApplicationPaths ApplicationPaths
        => Mock.Of<IApplicationPaths>(paths => paths.PluginsPath == Path && paths.PluginConfigurationsPath == Path && paths.DataPath == Path);

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
