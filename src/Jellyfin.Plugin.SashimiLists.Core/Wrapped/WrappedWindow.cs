namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

public sealed record WindowInfo(DateOnly Opens, DateOnly Closes, bool Open);

/// <summary>
/// The Dec 1 - Jan 7 season in which a year's Wrapped is visible to everyone. Past years
/// open again while the current season is open (2026-12-10, owner: every year shows in the
/// Wrapped row, but only during Wrapped).
/// </summary>
public static class WrappedWindow
{
    public static (int Year, WindowInfo Window) For(DateOnly today, int? requestedYear)
    {
        var season = today <= new DateOnly(today.Year, 1, 7) ? today.Year - 1 : today.Year;
        var year = requestedYear ?? season;
        var opens = new DateOnly(year, 12, 1);
        var closes = new DateOnly(year + 1, 1, 7);
        var open = year < season
            ? Open(today, season)
            : today >= opens && today <= closes;
        return (year, new WindowInfo(opens, closes, open));
    }

    private static bool Open(DateOnly today, int season) =>
        today >= new DateOnly(season, 12, 1) && today <= new DateOnly(season + 1, 1, 7);

    /// <summary>The IANA zone a client sent, or <paramref name="fallback"/> when missing or unknown.</summary>
    public static TimeZoneInfo ZoneOr(string? iana, TimeZoneInfo fallback)
    {
        ArgumentNullException.ThrowIfNull(fallback);
        if (string.IsNullOrWhiteSpace(iana))
        {
            return fallback;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(iana);
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException or System.Security.SecurityException)
        {
            return fallback;
        }
    }
}
