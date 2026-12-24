using Jellyfin.Plugin.CaptainsWheel.HomeScreen;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.HomeScreen;

public class ClientKindsTests
{
    [Theory]
    [InlineData("Jellyfin Web")]
    [InlineData("Jellyfin iOS")]
    [InlineData("Jellyfin iPadOS")]
    [InlineData("Jellyfin Android")]
    [InlineData("Jellyfin Android TV")]
    [InlineData("Android TV")]
    [InlineData("Jellyfin for WebOS")]
    public void FromName_WebClientsAndAndroidTv_AreMultiPart(string name)
        => Assert.Equal(ClientKind.MultiPart, ClientKinds.FromName(name));

    [Theory]
    [InlineData("Jellyfin Roku")]
    [InlineData("jellyfin roku")]
    public void FromName_Roku_IsRoku(string name)
        => Assert.Equal(ClientKind.Roku, ClientKinds.FromName(name));

    [Theory]
    [InlineData("Swiftfin tvOS")]
    [InlineData("Jellyfin tvOS")]
    public void FromName_AppleTv_IsAppleTv(string name)
        => Assert.Equal(ClientKind.AppleTv, ClientKinds.FromName(name));

    [Theory]
    [InlineData("")]
    [InlineData("Finamp")]
    [InlineData("Infuse")]
    public void FromName_OtherClients_AreUnknown(string name)
        => Assert.Equal(ClientKind.Unknown, ClientKinds.FromName(name));
}
