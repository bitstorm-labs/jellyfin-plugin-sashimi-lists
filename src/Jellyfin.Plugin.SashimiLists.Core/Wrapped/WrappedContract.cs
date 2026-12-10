using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

/// <summary>The Wrapped HTTP contract; names are pinned so clients never depend on server serializer settings.</summary>
public static class WrappedContract
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    /// <summary>
    /// Non-admins outside the window get no stats. Admins always get stats; outside the
    /// window the response says so with <c>window.open</c> true and <c>preview</c> true.
    /// </summary>
    public static WrappedDto ToDto(int year, WindowInfo window, bool isAdmin, WrappedStats? stats,
        IReadOnlyList<int>? pastYears = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        var showStats = window.Open || isAdmin;
        var preview = isAdmin && !window.Open;
        var shown = showStats ? stats : null;
        var windowDto = new WrappedWindowDto(Date(window.Opens), Date(window.Closes), showStats);
        if (shown is null)
        {
            return new WrappedDto(year, windowDto, preview, false, null, 0, 0, 0, null, [], null, null, null, null, null, 0, []);
        }

        return new WrappedDto(
            year,
            windowDto,
            preview,
            shown.Eligible,
            shown.Since is { } s ? Date(s) : null,
            Whole(shown.TotalSeconds),
            shown.Episodes,
            shown.Movies,
            shown.ShowOfYear is { } so ? new ShowOfYearDto(so.Id, so.Name, Whole(so.Seconds), so.Episodes) : null,
            shown.TopShows.Select(t => new TopShowDto(t.Id, t.Name, Whole(t.Seconds))).ToList(),
            shown.MovieOfYear is { } m ? new MovieOfYearDto(m.Id, m.Name, m.Plays) : null,
            shown.TopGenre?.Name,
            shown.ViewerType,
            shown.PeakHour,
            shown.BiggestDay is { } b ? new BiggestDayDto(Date(b.Date), Whole(b.Seconds)) : null,
            shown.LongestStreakDays,
            pastYears ?? []);
    }

    private static string Date(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static long Whole(double seconds) => (long)Math.Round(seconds, MidpointRounding.AwayFromZero);
}

public sealed record WrappedDto(
    [property: JsonPropertyName("year")] int Year,
    [property: JsonPropertyName("window")] WrappedWindowDto Window,
    [property: JsonPropertyName("preview")] bool Preview,
    [property: JsonPropertyName("eligible")] bool Eligible,
    [property: JsonPropertyName("since")] string? Since,
    [property: JsonPropertyName("totalSeconds")] long TotalSeconds,
    [property: JsonPropertyName("episodes")] int Episodes,
    [property: JsonPropertyName("movies")] int Movies,
    [property: JsonPropertyName("showOfYear")] ShowOfYearDto? ShowOfYear,
    [property: JsonPropertyName("topShows")] IReadOnlyList<TopShowDto> TopShows,
    [property: JsonPropertyName("movieOfYear")] MovieOfYearDto? MovieOfYear,
    [property: JsonPropertyName("topGenre")] string? TopGenre,
    [property: JsonPropertyName("viewerType")] string? ViewerType,
    [property: JsonPropertyName("peakHour")] int? PeakHour,
    [property: JsonPropertyName("biggestDay")] BiggestDayDto? BiggestDay,
    [property: JsonPropertyName("longestStreakDays")] int LongestStreakDays,
    [property: JsonPropertyName("pastYears")] IReadOnlyList<int> PastYears);

public sealed record WrappedWindowDto(
    [property: JsonPropertyName("opens")] string Opens,
    [property: JsonPropertyName("closes")] string Closes,
    [property: JsonPropertyName("open")] bool Open);

public sealed record ShowOfYearDto(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("seconds")] long Seconds,
    [property: JsonPropertyName("episodes")] int Episodes);

public sealed record TopShowDto(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("seconds")] long Seconds);

public sealed record MovieOfYearDto(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("plays")] int Plays);

public sealed record BiggestDayDto(
    [property: JsonPropertyName("date")] string Date,
    [property: JsonPropertyName("seconds")] long Seconds);
