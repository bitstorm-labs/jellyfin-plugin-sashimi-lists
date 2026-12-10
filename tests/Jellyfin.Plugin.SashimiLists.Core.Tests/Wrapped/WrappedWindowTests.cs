using Jellyfin.Plugin.SashimiLists.Core.Wrapped;

namespace Jellyfin.Plugin.SashimiLists.Core.Tests.Wrapped;

public sealed class WrappedWindowTests
{
    [Fact]
    public void JanuaryShowsPreviousYear()
    {
        var (year, w) = WrappedWindow.For(new DateOnly(2027, 1, 5), null);
        Assert.Equal(2026, year);
        Assert.True(w.Open);
        Assert.Equal(new DateOnly(2026, 12, 1), w.Opens);
        Assert.Equal(new DateOnly(2027, 1, 7), w.Closes);
    }

    [Fact]
    public void Jan8Closed()
    {
        var (year, w) = WrappedWindow.For(new DateOnly(2027, 1, 8), null);
        Assert.Equal(2027, year);
        Assert.False(w.Open);
    }

    [Fact]
    public void Dec1Opens()
    {
        Assert.False(WrappedWindow.For(new DateOnly(2026, 11, 30), null).Window.Open);
        Assert.True(WrappedWindow.For(new DateOnly(2026, 12, 1), null).Window.Open);
    }

    [Fact]
    public void RequestedYearWins()
    {
        var (year, w) = WrappedWindow.For(new DateOnly(2027, 1, 5), 2025);
        Assert.Equal(2025, year);
        Assert.Equal(new DateOnly(2025, 12, 1), w.Opens);
    }

    // 2026-12-10, owner: every year shows in the Wrapped row, but only during Wrapped.
    [Fact]
    public void PastYearsOpenWhileThisSeasonIsOpen()
    {
        Assert.True(WrappedWindow.For(new DateOnly(2026, 12, 10), 2025).Window.Open);
        Assert.True(WrappedWindow.For(new DateOnly(2027, 1, 5), 2024).Window.Open);
    }

    [Fact]
    public void PastYearsStayClosedOutsideTheSeason()
    {
        Assert.False(WrappedWindow.For(new DateOnly(2026, 6, 1), 2025).Window.Open);
        Assert.False(WrappedWindow.For(new DateOnly(2027, 1, 8), 2025).Window.Open);
    }

    [Fact]
    public void FutureYearsNeverOpenEarly()
    {
        Assert.False(WrappedWindow.For(new DateOnly(2026, 12, 10), 2027).Window.Open);
    }

    [Fact]
    public void BadTimeZoneFallsBackToServerZone()
    {
        Assert.Same(TimeZoneInfo.Utc, WrappedWindow.ZoneOr("Mars/Base", TimeZoneInfo.Utc));
        Assert.Same(TimeZoneInfo.Utc, WrappedWindow.ZoneOr(null, TimeZoneInfo.Utc));
        Assert.Same(TimeZoneInfo.Utc, WrappedWindow.ZoneOr("bad\0zone", TimeZoneInfo.Utc));
        Assert.Equal("America/Denver", WrappedWindow.ZoneOr("America/Denver", TimeZoneInfo.Utc).Id);
    }
}
