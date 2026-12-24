using Jellyfin.Data;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.LiveTv;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Playlists;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Controller.Session;
using MediaBrowser.Controller.TV;
using MediaBrowser.Model.Configuration;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Globalization;
using MediaBrowser.Model.Querying;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests;

/// <summary>
/// The parts of Jellyfin that the plugin uses: two accounts, and a library that keeps its items in
/// memory.
/// </summary>
internal sealed class JellyfinMocks : IDisposable
{
    private readonly Dictionary<Guid, BaseItem> _items = [];
    private readonly List<BaseItem> _titles = [];
    private readonly HashSet<Guid> _watchedIds = [];
    private readonly List<CollectionFolder> _libraries = [];
    private readonly Dictionary<Guid, Guid[]> _folders = [];

    public JellyfinMocks()
    {
        Administrator.AddDefaultPermissions();
        Administrator.SetPermission(PermissionKind.IsAdministrator, true);
        Child.AddDefaultPermissions();

        UserManager.Setup(manager => manager.GetUsers()).Returns([Administrator, Child]);
        UserManager.Setup(manager => manager.GetUserById(Administrator.Id)).Returns(Administrator);
        UserManager.Setup(manager => manager.GetUserById(Child.Id)).Returns(Child);

        LibraryManager.Setup(manager => manager.GetItemList(It.IsAny<InternalItemsQuery>()))
            .Returns((InternalItemsQuery query) => [.. _titles.Where(item => IsMatch(query, item))]);
        LibraryManager.Setup(manager => manager.GetItemIds(It.Is<InternalItemsQuery>(query => query.IsPlayed == true)))
            .Returns(() => [.. _watchedIds]);
        LibraryManager.Setup(manager => manager.GetItemIds(It.Is<InternalItemsQuery>(query => query.TopParentIds.Length > 0)))
            .Returns((InternalItemsQuery query) => [.. query.TopParentIds.SelectMany(folder => _folders[folder])]);
        RootFolder.Setup(folder => folder.GetChildren(It.IsAny<User>(), true, It.IsAny<InternalItemsQuery>())).Returns(() => [.. _libraries]);
        LibraryManager.Setup(manager => manager.GetUserRootFolder()).Returns(RootFolder.Object);
        LibraryManager.Setup(manager => manager.GetItemById(It.IsAny<Guid>())).Returns((Guid id) => _items.GetValueOrDefault(id));
        LibraryManager.Setup(manager => manager.CreateItem(It.IsAny<BaseItem>(), It.IsAny<BaseItem>()))
            .Callback((BaseItem item, BaseItem _) => _items[item.Id] = item);
        LibraryManager.Setup(manager => manager.DeleteItem(It.IsAny<BaseItem>(), It.IsAny<DeleteOptions>(), It.IsAny<bool>()))
            .Callback((BaseItem item, DeleteOptions _, bool _) => _items.Remove(item.Id));

        LibraryManager.Setup(manager => manager.GetCollectionFolders(It.IsAny<BaseItem>())).Returns([]);
        LibraryManager.Setup(manager => manager.GetLibraryOptions(It.IsAny<BaseItem>())).Returns(new LibraryOptions());

        DtoService.Setup(service => service.GetBaseItemDto(It.IsAny<BaseItem>(), It.IsAny<DtoOptions>(), It.IsAny<User>(), It.IsAny<BaseItem>()))
            .Returns((BaseItem item, DtoOptions _, User _, BaseItem _) => new BaseItemDto { Id = item.Id, Name = item.Name });
        ConfigurationManager.Setup(manager => manager.GetConfiguration("network")).Returns(new NetworkConfiguration());
        ConfigurationManager.Setup(manager => manager.Configuration).Returns(new ServerConfiguration());

        SeriesManager.Setup(manager => manager.GetNextUp(It.IsAny<NextUpQuery>(), It.IsAny<DtoOptions>())).Returns(new QueryResult<BaseItem>([]));

        // Jellyfin's entities get their services from static properties.
        BaseItem.ConfigurationManager = ConfigurationManager.Object;
        BaseItem.LibraryManager = LibraryManager.Object;
        BaseItem.LocalizationManager = Mock.Of<ILocalizationManager>();
        Video.RecordingsManager = Mock.Of<IRecordingsManager>();
    }

    public User Administrator { get; } = new("parent", "auth", "reset");

    public User Child { get; } = new("child", "auth", "reset");

    public TemporaryFolder Folder { get; } = new();

    public Mock<IUserManager> UserManager { get; } = new();

    public Mock<ILibraryManager> LibraryManager { get; } = new();

    public Mock<Folder> RootFolder { get; } = new();

    public Mock<ISessionManager> SessionManager { get; } = new();

    public Mock<IMediaEncoder> MediaEncoder { get; } = new();

    public Mock<IPlaylistManager> PlaylistManager { get; } = new();

    public Mock<ITVSeriesManager> SeriesManager { get; } = new();

    public Mock<IUserDataManager> UserDataManager { get; } = new();

    public Mock<IDtoService> DtoService { get; } = new();

    public Mock<IServerConfigurationManager> ConfigurationManager { get; } = new();

    public void Dispose() => Folder.Dispose();

    public void AddMovie(int number, string? rating = null, params string[] genres)
    {
        var movie = TestTitles.LibraryItem(number, rating, genres);
        AddTitle(movie);
    }

    public void AddSeries(Series series, params Episode[] episodes)
    {
        AddTitle(series);
        foreach (var episode in episodes)
        {
            episode.SeriesPresentationUniqueKey = series.PresentationUniqueKey;
            AddTitle(episode);
        }
    }

    /// <summary>
    /// Adds a library that every account can see.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="folders">The titles in each of its folders.</param>
    public void AddLibrary(string name, params int[][] folders)
    {
        var library = new CollectionFolder { Id = Guid.NewGuid(), Name = name };
        foreach (var titles in folders)
        {
            var folderId = Guid.NewGuid();
            _folders[folderId] = [.. titles.Select(TestTitles.Id)];
            library.PhysicalFolderIds = [.. library.PhysicalFolderIds, folderId];
        }

        _libraries.Add(library);
    }

    public void SetPosition(BaseItem item, long ticks)
        => UserDataManager.Setup(manager => manager.GetUserData(It.IsAny<User>(), item)).Returns(new UserItemData { Key = "key", PlaybackPositionTicks = ticks });

    public void MarkAsWatched(int number) => _watchedIds.Add(TestTitles.Id(number));

    /// <summary>
    /// Replaces ffmpeg by a shell script. That makes tests of everything around it fast.
    /// </summary>
    /// <param name="script">The script. By default it writes a different "video" every time.</param>
    public void UseFakeFfmpeg(string script = "cat > /dev/null; echo $$ > out.mp4")
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake ffmpeg is a shell script.");

        var path = Folder.File("fake-ffmpeg");
        File.WriteAllText(path, $"#!/bin/sh\n{script}\n");
#pragma warning disable CA1416 // Skipped on Windows above
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
#pragma warning restore CA1416
        MediaEncoder.Setup(encoder => encoder.EncoderPath).Returns(path);
    }

    /// <summary>
    /// Registers the mocks, and the plugin the way Jellyfin does it.
    /// </summary>
    /// <param name="services">The service collection.</param>
    public void Register(IServiceCollection services)
    {
        services.AddSingleton(Folder.ApplicationPaths);
        services.AddSingleton(UserManager.Object);
        services.AddSingleton(LibraryManager.Object);
        services.AddSingleton(SessionManager.Object);
        services.AddSingleton(MediaEncoder.Object);
        services.AddSingleton(DtoService.Object);
        services.AddSingleton(ConfigurationManager.Object);
        services.AddSingleton(PlaylistManager.Object);
        services.AddSingleton(Mock.Of<IProviderManager>());
        services.AddSingleton(UserDataManager.Object);
        services.AddSingleton(SeriesManager.Object);
        services.AddSingleton(Mock.Of<IMediaSourceManager>());
        services.AddLogging(logging => logging.AddProvider(new TestOutputLoggerProvider()));
        new PluginServiceRegistrator().RegisterServices(services, null!);
    }

    private static bool IsMatch(InternalItemsQuery query, BaseItem item)
        => query.IncludeItemTypes.Contains(item.GetBaseItemKind())
            && (query.SeriesPresentationUniqueKey is not { } key || (item is Episode episode && episode.SeriesPresentationUniqueKey == key));

    private void AddTitle(BaseItem item)
    {
        _titles.Add(item);
        _items[item.Id] = item;
    }
}
