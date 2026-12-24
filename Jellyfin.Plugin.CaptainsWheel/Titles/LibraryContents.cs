namespace Jellyfin.Plugin.CaptainsWheel.Titles;

/// <summary>
/// The movies and TV shows in one of the server's libraries.
/// </summary>
/// <param name="Name">The name of the library.</param>
/// <param name="TitleIds">The ids of its titles, without dashes. Some may not be on the wheel.</param>
public sealed record LibraryContents(string Name, IReadOnlySet<string> TitleIds);
