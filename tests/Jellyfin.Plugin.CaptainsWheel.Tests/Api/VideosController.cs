using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.Api;

/// <summary>
/// Stands in for the controller of the same name in Jellyfin. The plugin recognizes it by the names
/// of the controller, the action and its parameters.
/// </summary>
[ApiController]
[Authorize]
public class VideosController : ControllerBase
{
    [HttpGet("Videos/{itemId}/AdditionalParts")]
    public QueryResult<BaseItemDto> GetAdditionalPart([FromRoute] Guid itemId, [FromQuery] Guid? userId)
        => new([]);
}
