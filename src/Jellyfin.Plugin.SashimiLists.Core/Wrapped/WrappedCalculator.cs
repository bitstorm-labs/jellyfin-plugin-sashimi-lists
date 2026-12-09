namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

public sealed record NamedSeconds(string? Id, string Name, double Seconds);

public sealed record ShowStat(string? Id, string Name, double Seconds, int Episodes);

public sealed record MovieStat(string? Id, string Name, int Plays);

public sealed record DayStat(DateOnly Date, double Seconds);

public sealed record WrappedStats(
    DateOnly? Since,
    double TotalSeconds,
    int Episodes,
    int Movies,
    ShowStat? ShowOfYear,
    IReadOnlyList<ShowStat> TopShows,
    MovieStat? MovieOfYear,
    NamedSeconds? TopGenre,
    string? ViewerType,
    int? PeakHour,
    DayStat? BiggestDay,
    int LongestStreakDays)
{
    public bool Eligible => TotalSeconds >= 3600;
}

public static class WrappedCalculator
{
    private const double StreakDaySeconds = 600;
    private const int TopShowCount = 5;

    public static WrappedStats Compute(IEnumerable<PlayRecord> plays, int year, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(plays);
        ArgumentNullException.ThrowIfNull(zone);

        // Filter to the year first so a viewing can't straddle the year boundary.
        var local = Identities.Resolve(plays)
            .Select(p => (Play: p, Start: TimeZoneInfo.ConvertTime(p.StartedAt, zone)))
            .Where(x => x.Start.Year == year)
            .ToList();
        var viewings = Viewings.Merge(local.Select(x => x.Play));
        var sittings = local
            .Select(x => (x.Play, x.Start, Seconds: Viewings.SittingSeconds(x.Play)))
            .Where(x => x.Seconds >= 60)
            .ToList();

        var total = sittings.Sum(x => x.Seconds);
        var since = sittings.Count == 0 ? (DateOnly?)null : sittings.Min(x => DateOnly.FromDateTime(x.Start.DateTime));

        var counted = viewings.Where(v => v.Counted).ToList();
        var episodeViewings = counted.Where(v => v.First.Kind == PlayKind.Episode).ToList();
        var movieViewings = counted.Where(v => v.First.Kind == PlayKind.Movie).ToList();

        // Episodes with neither a series id nor a series name count in the totals but
        // can't be ranked as a show.
        var episodeCounts = episodeViewings
            .Where(v => ShowKey(v.First) is not null)
            .GroupBy(v => ShowKey(v.First)!)
            .ToDictionary(g => g.Key, g => g.Count());
        var topShows = sittings
            .Where(x => x.Play.Kind == PlayKind.Episode && ShowKey(x.Play) is not null)
            .GroupBy(x => ShowKey(x.Play)!)
            .Select(g => new ShowStat(
                g.Select(x => x.Play.SeriesId).FirstOrDefault(id => id is not null)?.ToString("N"),
                g.Select(x => x.Play.SeriesName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? string.Empty,
                g.Sum(x => x.Seconds),
                episodeCounts.GetValueOrDefault(g.Key)))
            .OrderByDescending(s => s.Seconds)
            .ThenBy(s => s.Name, StringComparer.Ordinal)
            .Take(TopShowCount)
            .ToList();

        var movieSeconds = sittings
            .Where(x => x.Play.Kind == PlayKind.Movie)
            .GroupBy(x => x.Play.ItemKey)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Seconds));
        var movieGroups = movieViewings.GroupBy(v => v.First.ItemKey).ToList();
        var movieOfYear = movieGroups
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => movieSeconds[g.Key])
            .ThenBy(g => g.First().First.Title, StringComparer.Ordinal)
            .Select(g => new MovieStat(
                g.Select(v => v.First.ItemId).FirstOrDefault(id => id is not null)?.ToString("N"),
                g.First().First.Title,
                g.Count()))
            .FirstOrDefault();

        var topGenre = sittings
            .Where(x => x.Play.Genres.Count > 0)
            .GroupBy(x => x.Play.Genres[0], StringComparer.OrdinalIgnoreCase)
            .Select(g => new NamedSeconds(null, g.Key, g.Sum(x => x.Seconds)))
            .OrderByDescending(g => g.Seconds)
            .ThenBy(g => g.Name, StringComparer.Ordinal)
            .FirstOrDefault();

        var byHour = sittings.GroupBy(x => x.Start.Hour).ToDictionary(g => g.Key, g => g.Sum(x => x.Seconds));
        int? peakHour = byHour.Count == 0
            ? null
            : byHour.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).First().Key;

        var byDay = sittings
            .GroupBy(x => DateOnly.FromDateTime(x.Start.DateTime))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Seconds));
        var biggest = byDay.Count == 0
            ? null
            : byDay.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Select(kv => new DayStat(kv.Key, kv.Value)).First();

        return new WrappedStats(
            since,
            total,
            episodeViewings.Count,
            movieGroups.Count,
            topShows.FirstOrDefault(),
            topShows,
            movieOfYear,
            topGenre,
            ViewerType(byHour),
            peakHour,
            biggest,
            LongestStreak(byDay));
    }

    /// <summary>Null when the episode names no show. Names compare case-insensitively.</summary>
    private static string? ShowKey(PlayRecord p) =>
        p.SeriesId?.ToString("N")
        ?? (string.IsNullOrWhiteSpace(p.SeriesName) ? null : "name:" + p.SeriesName.Trim().ToUpperInvariant());

    private static string? ViewerType(Dictionary<int, double> byHour)
    {
        if (byHour.Count == 0)
        {
            return null;
        }

        double Sum(Func<int, bool> inBucket) => byHour.Where(kv => inBucket(kv.Key)).Sum(kv => kv.Value);
        var buckets = new (string Name, double Seconds)[]
        {
            ("early_bird", Sum(h => h is >= 5 and < 11)),
            ("daytime", Sum(h => h is >= 11 and < 17)),
            ("prime_time", Sum(h => h is >= 17 and < 22)),
            ("night_owl", Sum(h => h >= 22 || h < 5)),
        };
        return buckets.MaxBy(b => b.Seconds).Name;
    }

    private static int LongestStreak(Dictionary<DateOnly, double> byDay)
    {
        var days = byDay.Where(kv => kv.Value >= StreakDaySeconds).Select(kv => kv.Key).Order().ToList();
        int best = 0, run = 0;
        DateOnly? prev = null;
        foreach (var day in days)
        {
            run = prev is { } p && p.AddDays(1) == day ? run + 1 : 1;
            best = Math.Max(best, run);
            prev = day;
        }

        return best;
    }
}
