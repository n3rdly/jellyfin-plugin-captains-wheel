using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediaBrowser.Common.Configuration;

namespace Jellyfin.Plugin.CaptainsWheel.ParentalControls;

/// <summary>
/// Stores the parental controls of all accounts.
/// </summary>
/// <remarks>
/// This does not use Jellyfin's own plugin configuration, which starts over with the defaults if
/// its file is damaged. That would silently put every blocked movie back on the wheel. Here every
/// member throws an <see cref="InvalidDataException"/> instead.
/// </remarks>
public sealed class ControlStore
{
    private readonly string _path;
    private readonly Lock _lock = new();
    private ControlData? _data;

    /// <summary>
    /// Initializes a new instance of the <see cref="ControlStore"/> class.
    /// </summary>
    /// <param name="applicationPaths">Instance of the <see cref="IApplicationPaths"/> interface.</param>
    public ControlStore(IApplicationPaths applicationPaths)
    {
        // The plugin was called Movie Wheel before version 1.6. With another file name everybody's
        // parental controls would be gone after the update.
        _path = Path.Combine(applicationPaths.PluginConfigurationsPath, "movie-wheel.json");
    }

    /// <summary>
    /// Gets the restrictions that apply to every account, in addition to its own.
    /// </summary>
    public Restrictions Everyone
    {
        get
        {
            lock (_lock)
            {
                return Load().Everyone;
            }
        }
    }

    /// <summary>
    /// Gets the restrictions of an account. The ones for everyone apply in addition.
    /// </summary>
    /// <param name="userId">The account.</param>
    /// <returns>The restrictions.</returns>
    public Restrictions GetRestrictions(Guid userId)
    {
        lock (_lock)
        {
            return Load().Users.TryGetValue(userId, out var account) ? account.Restrictions : Restrictions.None;
        }
    }

    /// <summary>
    /// Gets a value that changes whenever the restrictions that apply to an account do. It is
    /// stable across restarts, so it can be saved along with anything made under them.
    /// </summary>
    /// <param name="userId">The account.</param>
    /// <returns>The fingerprint.</returns>
    public string GetFingerprint(Guid userId)
    {
        lock (_lock)
        {
            Restrictions[] applied = [Load().Everyone, GetRestrictions(userId)];
            return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(applied)));
        }
    }

    /// <summary>
    /// Sets the restrictions that apply to every account.
    /// </summary>
    /// <param name="restrictions">The restrictions.</param>
    public void SetEveryone(Restrictions restrictions)
    {
        lock (_lock)
        {
            Save(Load() with { Everyone = restrictions });
        }
    }

    /// <summary>
    /// Sets the restrictions of an account.
    /// </summary>
    /// <param name="userId">The account.</param>
    /// <param name="restrictions">The restrictions.</param>
    public void SetRestrictions(Guid userId, Restrictions restrictions)
    {
        lock (_lock)
        {
            var data = Load();
            var users = new Dictionary<Guid, SavedAccount>(data.Users) { [userId] = new SavedAccount(restrictions) };
            Save(data with { Users = users });
        }
    }

    // Json can leave out members that the nullable annotations promise are there.
    private static bool IsComplete(Restrictions? restrictions)
        => restrictions is { BlockedGenres: not null, BlockedRatings: not null };

    private ControlData Load()
    {
        if (_data is not null)
        {
            return _data;
        }

        if (!File.Exists(_path))
        {
            return _data = new ControlData(Restrictions.None, []);
        }

        var data = JsonSerializer.Deserialize<ControlData>(File.ReadAllText(_path));
        if (data is null
            || !IsComplete(data.Everyone)
            || data.Users is null
            || !data.Users.Values.All(account => IsComplete(account?.Restrictions)))
        {
            throw new InvalidDataException(_path + " is damaged. Fix it, or delete it to clear all Captain's Wheel parental controls.");
        }

        return _data = data;
    }

    private void Save(ControlData data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        JsonFile.Write(_path, data);
        _data = data;
    }

    // The JSON names are part of the saved file, so they must not change.
    private sealed record ControlData(
        [property: JsonPropertyName("Everyone")] Restrictions Everyone,
        [property: JsonPropertyName("Users")] Dictionary<Guid, SavedAccount> Users);

    // Versions before 1.4 also saved a hashed PIN here. It is ignored, and gone once an
    // administrator saves a change.
    private sealed record SavedAccount(
        [property: JsonPropertyName("Rules")] Restrictions Restrictions);
}
