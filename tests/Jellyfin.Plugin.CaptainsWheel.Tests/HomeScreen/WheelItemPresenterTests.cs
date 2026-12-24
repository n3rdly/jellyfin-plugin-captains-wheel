using System.Text.Json;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.CaptainsWheel.HomeScreen;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.HomeScreen;

public class WheelItemPresenterTests
{
    // Clients list the winner before the wheel has spun, so nothing sent to them may name it.
    [Fact]
    public void HideIdentity_LeavesNoTraceOfTheMovie()
    {
        const string Secret = "Akira";
        var item = new BaseItemDto
        {
            Id = TestTitles.Id(1),
            Name = Secret,
            OriginalTitle = Secret,
            SortName = Secret,
            ForcedSortName = Secret,
            Overview = Secret,
            Path = "/movies/" + Secret,
            Taglines = [Secret],
            Genres = [Secret],
            Tags = [Secret],
            Studios = [new NameGuidPair { Name = Secret }],
            GenreItems = [new NameGuidPair { Name = Secret }],
            People = [new BaseItemPerson { Name = Secret }],
            ProviderIds = new Dictionary<string, string> { ["Tmdb"] = Secret },
            ExternalUrls = [new() { Name = Secret, Url = Secret }],
            RemoteTrailers = [new MediaUrl { Name = Secret, Url = Secret }],
            ImageTags = new Dictionary<ImageType, string> { [ImageType.Primary] = Secret },
            BackdropImageTags = [Secret],
            ProductionYear = 1988,
            PremiereDate = new DateTime(1988, 7, 16, 0, 0, 0, DateTimeKind.Utc)
        };

        WheelItemPresenter.HideIdentity(item);

        var json = JsonSerializer.Serialize(item);
        Assert.DoesNotContain(Secret, json, StringComparison.Ordinal);
        Assert.DoesNotContain("1988", json, StringComparison.Ordinal);
        Assert.Equal(TestTitles.Id(1), item.Id);
    }

    [Fact]
    public void PresentAsMultiPartMovie_WatchedVideo_LooksNew()
    {
        var item = new BaseItemDto
        {
            Type = BaseItemKind.Video,
            UserData = new UserItemDataDto { Key = "key", Played = true, PlaybackPositionTicks = 5, PlayedPercentage = 50 }
        };

        WheelItemPresenter.PresentAsMultiPartMovie(item);

        Assert.Equal(BaseItemKind.Movie, item.Type);
        Assert.Equal(2, item.PartCount);
        Assert.False(item.UserData.Played);
        Assert.Equal(0, item.UserData.PlaybackPositionTicks);
        Assert.Null(item.UserData.PlayedPercentage);
    }
}
