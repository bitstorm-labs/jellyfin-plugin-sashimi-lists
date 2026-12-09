namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

public sealed record ImportPlayDto(
    string? Source,
    string? SourceId,
    string? UserId,
    string? Kind,
    DateTimeOffset StartedAt,
    double WatchedSeconds,
    double? RuntimeSeconds,
    double? EndPositionSeconds,
    string? ItemId,
    string? Title,
    int? Year,
    string? SeriesId,
    string? SeriesName,
    int? Season,
    int? Episode,
    List<string>? Genres,
    Dictionary<string, string>? ProviderIds);

/// <summary>Pure validation of an import upload; the caller writes the accepted plays.</summary>
public static class ImportBatch
{
    public const int MaxPlays = 5000;
    private const double MaxWatchedSeconds = 86400;

    public static (List<(Guid User, PlayRecord Play)> Accepted, List<string> Rejected) Validate(
        IEnumerable<ImportPlayDto> plays,
        Func<Guid, bool> userExists,
        DateTimeOffset? cutOver)
    {
        ArgumentNullException.ThrowIfNull(plays);
        ArgumentNullException.ThrowIfNull(userExists);
        var list = plays as IReadOnlyCollection<ImportPlayDto> ?? plays.ToList();
        var accepted = new List<(Guid, PlayRecord)>();
        var rejected = new List<string>();
        if (list.Count > MaxPlays)
        {
            rejected.Add("too many");
            return (accepted, rejected);
        }

        foreach (var dto in list)
        {
            var (user, play, reason) = dto is null ? (default, null, "missing play") : Check(dto, userExists, cutOver);
            if (play is null)
            {
                rejected.Add($"{dto?.SourceId ?? "<null>"}: {reason}");
            }
            else
            {
                accepted.Add((user, play));
            }
        }

        return (accepted, rejected);
    }

    private static (Guid User, PlayRecord? Play, string? Reason) Check(ImportPlayDto d, Func<Guid, bool> userExists, DateTimeOffset? cutOver)
    {
        if (string.IsNullOrWhiteSpace(d.Source) || string.IsNullOrWhiteSpace(d.SourceId))
        {
            return (default, null, "missing source or sourceId");
        }

        if (!Guid.TryParse(d.UserId, out var user) || !userExists(user))
        {
            return (default, null, "unknown user");
        }

        var kind = PlayKind.Movie;
        if (string.Equals(d.Kind, "Episode", StringComparison.OrdinalIgnoreCase))
        {
            kind = PlayKind.Episode;
        }
        else if (!string.Equals(d.Kind, "Movie", StringComparison.OrdinalIgnoreCase))
        {
            return (default, null, "unsupported kind");
        }

        if (cutOver is { } cut && d.StartedAt >= cut)
        {
            return (default, null, "after cut-over");
        }

        if (!double.IsFinite(d.WatchedSeconds) || d.WatchedSeconds < 0 || d.WatchedSeconds > MaxWatchedSeconds)
        {
            return (default, null, "invalid watchedSeconds");
        }

        DateTimeOffset ended;
        try
        {
            ended = d.StartedAt.AddSeconds(d.WatchedSeconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            return (default, null, "invalid startedAt");
        }

        var play = new PlayRecord(
            d.Source + ":" + d.SourceId,
            kind,
            d.StartedAt,
            ended,
            null,
            d.EndPositionSeconds,
            d.WatchedSeconds,
            d.RuntimeSeconds,
            Guid.TryParse(d.ItemId, out var item) ? item : null,
            d.Title ?? string.Empty,
            d.Year,
            Guid.TryParse(d.SeriesId, out var series) ? series : null,
            d.SeriesName,
            d.Season,
            d.Episode,
            d.Genres ?? [],
            d.ProviderIds ?? []);
        return (user, play, null);
    }
}
