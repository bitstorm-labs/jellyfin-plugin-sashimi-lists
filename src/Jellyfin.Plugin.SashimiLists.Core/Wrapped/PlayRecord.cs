namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

public enum PlayKind
{
    Movie,
    Episode,
}

/// <summary>
/// One finished play. <see cref="Key"/> is <c>"jf:" + playSessionId</c> for plays the
/// plugin recorded and <c>source:sourceId</c> for imports, so re-adding is a no-op.
/// </summary>
public sealed record PlayRecord(
    string Key,
    PlayKind Kind,
    DateTimeOffset StartedAt,
    DateTimeOffset EndedAt,
    double? StartPositionSeconds,
    double? EndPositionSeconds,
    double WatchedSeconds,
    double? RuntimeSeconds,
    Guid? ItemId,
    string Title,
    int? Year,
    Guid? SeriesId,
    string? SeriesName,
    int? Season,
    int? Episode,
    IReadOnlyList<string> Genres,
    IReadOnlyDictionary<string, string> ProviderIds)
{
    /// <summary>
    /// Stable identity of the title across plays and imports. Unmatched episodes include the
    /// title so episodes without season/episode numbers don't collapse into one.
    /// </summary>
    public string ItemKey => ItemId?.ToString("N")
        ?? (Kind == PlayKind.Episode ? $"ep:{SeriesName}|{Season}|{Episode}|{Title}" : $"mv:{Title}|{Year}");
}
