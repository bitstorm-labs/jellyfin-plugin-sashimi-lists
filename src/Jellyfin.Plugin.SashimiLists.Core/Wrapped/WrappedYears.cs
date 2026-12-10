namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

/// <summary>The other years a viewer has a Wrapped for, so the row can show one card a year.</summary>
public static class WrappedYears
{
    /// <summary>
    /// Years before <paramref name="year"/> whose Wrapped is eligible in <paramref name="zone"/>,
    /// newest first. A play near New Year can fall in the year before its UTC file, so each
    /// file also nominates the year before it.
    /// </summary>
    public static IReadOnlyList<int> Past(IPlayStore store, Guid userId, int year, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(zone);
        return [.. store.Years(userId)
            .SelectMany(y => new[] { y, y - 1 })
            .Where(y => y < year && y > 0)
            .Distinct()
            .OrderDescending()
            .Where(y => WrappedCalculator.Compute(store.Read(userId, y), y, zone).Eligible)];
    }
}
