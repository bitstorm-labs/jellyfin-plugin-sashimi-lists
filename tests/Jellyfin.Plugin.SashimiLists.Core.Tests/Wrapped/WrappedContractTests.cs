using System.Text.Json;
using Jellyfin.Plugin.SashimiLists.Core.Wrapped;

namespace Jellyfin.Plugin.SashimiLists.Core.Tests.Wrapped;

public sealed class WrappedContractTests
{
    private static readonly WrappedStats Stats = new(
        new DateOnly(2026, 2, 3), 7200.4, 12, 3,
        new ShowStat("aa", "Show", 3600.6, 9),
        new List<ShowStat> { new("aa", "Show", 3600.6, 9) },
        new MovieStat("bb", "Film", 2), new NamedSeconds(null, "Drama", 100), "night_owl", 22,
        new DayStat(new DateOnly(2026, 5, 6), 5000), 4);

    private static readonly WindowInfo Closed = new(new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 7), false);
    private static readonly WindowInfo Open = Closed with { Open = true };

    [Fact]
    public void NonAdminOutsideWindowGetsNoStats()
    {
        var d = WrappedContract.ToDto(2026, Closed, false, Stats);
        Assert.False(d.Window.Open);
        Assert.False(d.Eligible);
        Assert.False(d.Preview);
        Assert.Null(d.Since);
        Assert.Equal(0, d.TotalSeconds);
        Assert.Null(d.ShowOfYear);
        Assert.Empty(d.TopShows);
        Assert.Null(d.PeakHour);
    }

    [Fact]
    public void AdminOutsideWindowGetsPreview()
    {
        var d = WrappedContract.ToDto(2026, Closed, true, Stats);
        Assert.True(d.Window.Open);
        Assert.True(d.Preview);
        Assert.True(d.Eligible);
        Assert.Equal(7200, d.TotalSeconds);
        Assert.Equal("2026-02-03", d.Since);
        Assert.Equal("Drama", d.TopGenre);
    }

    [Fact]
    public void UserInsideWindowIsNotPreview()
    {
        var d = WrappedContract.ToDto(2026, Open, false, Stats);
        Assert.False(d.Preview);
        Assert.True(d.Window.Open);
        Assert.Equal(12, d.Episodes);
    }

    [Fact]
    public void JsonFieldNamesAreCamelCase()
    {
        var json = JsonSerializer.Serialize(WrappedContract.ToDto(2026, Open, false, Stats), WrappedContract.JsonOptions);
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        Assert.Equal(
            new[] { "year", "window", "preview", "eligible", "since", "totalSeconds", "episodes", "movies", "showOfYear", "topShows", "movieOfYear", "topGenre", "viewerType", "peakHour", "biggestDay", "longestStreakDays", "pastYears" },
            r.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(new[] { "opens", "closes", "open" }, r.GetProperty("window").EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("2026-12-01", r.GetProperty("window").GetProperty("opens").GetString());
        Assert.Equal(new[] { "id", "name", "seconds", "episodes" }, r.GetProperty("showOfYear").EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(new[] { "id", "name", "seconds" }, r.GetProperty("topShows")[0].EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(new[] { "id", "name", "plays" }, r.GetProperty("movieOfYear").EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(new[] { "date", "seconds" }, r.GetProperty("biggestDay").EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(JsonValueKind.Number, r.GetProperty("totalSeconds").ValueKind);
    }

    [Fact]
    public void NullStatsSerializeAsNulls()
    {
        var json = JsonSerializer.Serialize(WrappedContract.ToDto(2026, Open, false, null), WrappedContract.JsonOptions);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("showOfYear").ValueKind);
        Assert.Equal(JsonValueKind.Array, doc.RootElement.GetProperty("topShows").ValueKind);
        Assert.False(doc.RootElement.GetProperty("eligible").GetBoolean());
    }

    // 2026-12-10: every year a viewer has a Wrapped for shows in the row, during Wrapped.
    [Fact]
    public void PastYearsRideAlongWhenStatsShow()
    {
        var d = WrappedContract.ToDto(2026, Open, false, Stats, [2025, 2024]);
        Assert.Equal(new[] { 2025, 2024 }, d.PastYears);
        var json = JsonSerializer.Serialize(d, WrappedContract.JsonOptions);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(2025, doc.RootElement.GetProperty("pastYears")[0].GetInt32());
    }

    [Fact]
    public void NoPastYearsWithoutStats()
    {
        Assert.Empty(WrappedContract.ToDto(2026, Closed, false, Stats, [2025]).PastYears);
        Assert.Empty(WrappedContract.ToDto(2026, Open, false, null).PastYears);
    }
}
