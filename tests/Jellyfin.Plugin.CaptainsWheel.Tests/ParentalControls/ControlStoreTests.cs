using Jellyfin.Plugin.CaptainsWheel.ParentalControls;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.ParentalControls;

public sealed class ControlStoreTests : IDisposable
{
    private const string FileName = "movie-wheel.json";

    private readonly Guid _userId = Guid.NewGuid();
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void SetRestrictions_AfterRestart_AreKept()
    {
        var store = CreateStore();
        store.SetEveryone(new Restrictions(["Horror"], []));
        store.SetRestrictions(_userId, new Restrictions([], ["R"]));

        var reloaded = CreateStore();

        Assert.Equal(["Horror"], reloaded.Everyone.BlockedGenres);
        Assert.Equal(["R"], reloaded.GetRestrictions(_userId).BlockedRatings);
        Assert.True(reloaded.GetRestrictions(Guid.NewGuid()).IsEmpty);
        Assert.Equal(store.GetFingerprint(_userId), reloaded.GetFingerprint(_userId));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"Everyone":{"Genres":["Horror"]},"Users":{}}""")]
    [InlineData("""{"Everyone":{"Genres":[],"Ratings":[]},"Users":{"7b0c0c64-5b0e-4a53-9d0c-6a1f0d3e92b1":{}}}""")]
    public void Everyone_DamagedFile_ThrowsAndKeepsFile(string content)
    {
        File.WriteAllText(_folder.File(FileName), content);

        Assert.ThrowsAny<Exception>(() => CreateStore().Everyone);
        Assert.ThrowsAny<Exception>(() => CreateStore().SetEveryone(Restrictions.None));
        Assert.Equal(content, File.ReadAllText(_folder.File(FileName)));
    }

    // Guards the names in the file: changing them would drop everybody's parental controls. Accounts
    // could have a PIN in these versions.
    [Fact]
    public void GetRestrictions_FileFromVersion137_IsReadAndLosesItsPins()
    {
        const string Content = """
            {
              "Everyone": { "Genres": ["Horror"], "Ratings": [], "IsEmpty": false },
              "Users": {
                "USER_ID": {
                  "Rules": { "Genres": [], "Ratings": ["R"], "IsEmpty": false },
                  "Salt": "c2FsdA==",
                  "Hash": "aGFzaA==",
                  "HasPin": true
                }
              }
            }
            """;
        File.WriteAllText(_folder.File(FileName), Content.Replace("USER_ID", _userId.ToString(), StringComparison.Ordinal));

        var store = CreateStore();

        Assert.Equal(["Horror"], store.Everyone.BlockedGenres);
        Assert.Equal(["R"], store.GetRestrictions(_userId).BlockedRatings);

        store.SetEveryone(Restrictions.None);

        Assert.DoesNotContain("Hash", File.ReadAllText(_folder.File(FileName)), StringComparison.Ordinal);
        Assert.Equal(["R"], CreateStore().GetRestrictions(_userId).BlockedRatings);
    }

    [Fact]
    public void GetFingerprint_ChangesWithTheRestrictionsThatApply()
    {
        var store = CreateStore();
        var original = store.GetFingerprint(_userId);

        store.SetRestrictions(Guid.NewGuid(), new Restrictions(["Horror"], []));
        Assert.Equal(original, store.GetFingerprint(_userId));

        store.SetEveryone(new Restrictions(["Horror"], []));
        Assert.NotEqual(original, store.GetFingerprint(_userId));

        store.SetEveryone(Restrictions.None);
        Assert.Equal(original, store.GetFingerprint(_userId));

        store.SetRestrictions(_userId, new Restrictions(["Horror"], []));
        Assert.NotEqual(original, store.GetFingerprint(_userId));
    }

    [Fact]
    public void Save_File_IsOnlyReadableByItsOwner()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no Unix file modes.");

        CreateStore().SetEveryone(new Restrictions(["Horror"], []));

#pragma warning disable CA1416 // Skipped on Windows above
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(_folder.File(FileName)));
#pragma warning restore CA1416
    }

    private ControlStore CreateStore() => new(_folder.ApplicationPaths);
}
