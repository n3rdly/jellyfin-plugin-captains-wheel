using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.CaptainsWheel.Api.Models;

/// <summary>
/// A request to replace the restrictions of an account or of everyone. ASP.NET Core validates it
/// and refuses invalid ones with status 400.
/// </summary>
public sealed class RestrictionsRequest : IValidatableObject
{
    private const int MaxNames = 1000;
    private const int MaxNameLength = 300;

    /// <summary>
    /// Gets or sets all genres to block.
    /// </summary>
    [JsonPropertyName("blockedGenres")]
    [Required]
    [MaxLength(MaxNames)]
    public IReadOnlyList<string> BlockedGenres { get; set; } = null!;

    /// <summary>
    /// Gets or sets all ratings to block.
    /// </summary>
    [JsonPropertyName("blockedRatings")]
    [Required]
    [MaxLength(MaxNames)]
    public IReadOnlyList<string> BlockedRatings { get; set; } = null!;

    /// <inheritdoc />
    /// <remarks>
    /// The attributes cannot check the names in a list. Json can contain <c>null</c> there, whatever
    /// the nullable annotations say.
    /// </remarks>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BlockedGenres.Concat(BlockedRatings).Any(name => name is not { Length: <= MaxNameLength }))
        {
            yield return new ValidationResult($"Names must be given, and have {MaxNameLength} characters at most.");
        }
    }
}
