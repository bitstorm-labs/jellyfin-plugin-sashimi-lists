namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

/// <summary>
/// Gives unmatched plays (imports, or titles since removed from the library) the library ids
/// that matched plays of the same title carry, so one show or movie is one entry. Names
/// compare case-insensitively; a name that maps to more than one id is left alone rather
/// than guessed.
/// </summary>
public static class Identities
{
    public static IReadOnlyList<PlayRecord> Resolve(IEnumerable<PlayRecord> plays)
    {
        ArgumentNullException.ThrowIfNull(plays);
        var list = plays.ToList();

        var seriesIds = Unique(list
            .Where(p => p.Kind == PlayKind.Episode && p.SeriesId is not null)
            .Select(p => (Key: Name(p.SeriesName), Id: p.SeriesId!.Value)));
        var movieIds = Unique(list
            .Where(p => p.Kind == PlayKind.Movie && p.ItemId is not null)
            .Select(p => (Key: MovieKey(p), Id: p.ItemId!.Value)));

        // Episode ids need the series id too, so resolve shows first.
        var shows = list.Select(p => ResolveSeries(p, seriesIds)).ToList();
        var episodeIds = Unique(shows
            .Where(p => p.Kind == PlayKind.Episode && p.ItemId is not null)
            .Select(p => (Key: EpisodeKey(p), Id: p.ItemId!.Value)));

        return shows.Select(p => p.ItemId is not null
                ? p
                : p.Kind == PlayKind.Movie
                    ? Lookup(movieIds, MovieKey(p)) is { } movie ? p with { ItemId = movie } : p
                    : Lookup(episodeIds, EpisodeKey(p)) is { } episode ? p with { ItemId = episode } : p)
            .ToList();
    }

    private static PlayRecord ResolveSeries(PlayRecord p, Dictionary<string, Guid?> seriesIds) =>
        p.Kind == PlayKind.Episode && p.SeriesId is null && Lookup(seriesIds, Name(p.SeriesName)) is { } id
            ? p with { SeriesId = id }
            : p;

    private static Guid? Lookup(Dictionary<string, Guid?> map, string? key) =>
        key is not null && map.TryGetValue(key, out var id) ? id : null;

    /// <summary>Key to id, or to null when the key is ambiguous.</summary>
    private static Dictionary<string, Guid?> Unique(IEnumerable<(string? Key, Guid Id)> pairs)
    {
        var map = new Dictionary<string, Guid?>(StringComparer.Ordinal);
        foreach (var (key, id) in pairs)
        {
            if (key is null)
            {
                continue;
            }

            if (!map.TryGetValue(key, out var existing))
            {
                map[key] = id;
            }
            else if (existing != id)
            {
                map[key] = null;
            }
        }

        return map;
    }

    private static string? Name(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : name.Trim().ToUpperInvariant();

    private static string? MovieKey(PlayRecord p) =>
        Name(p.Title) is { } title ? $"{title}|{p.Year}" : null;

    /// <summary>Only numbered episodes of a known show resolve: a title alone is too loose.</summary>
    private static string? EpisodeKey(PlayRecord p) =>
        p.SeriesId is { } series && p.Season is { } season && p.Episode is { } episode
            ? $"{series:N}|{season}|{episode}"
            : null;
}
