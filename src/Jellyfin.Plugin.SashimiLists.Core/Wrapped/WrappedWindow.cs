namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

public sealed record WindowInfo(DateOnly Opens, DateOnly Closes, bool Open);

/// <summary>The Dec 1 - Jan 7 season in which a year's Wrapped is visible to everyone.</summary>
public static class WrappedWindow
{
    public static (int Year, WindowInfo Window) For(DateOnly today, int? requestedYear)
    {
        var year = requestedYear ?? (today <= new DateOnly(today.Year, 1, 7) ? today.Year - 1 : today.Year);
        var opens = new DateOnly(year, 12, 1);
        var closes = new DateOnly(year + 1, 1, 7);
        return (year, new WindowInfo(opens, closes, today >= opens && today <= closes));
    }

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
