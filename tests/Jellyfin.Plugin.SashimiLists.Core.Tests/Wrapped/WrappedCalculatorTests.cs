using Jellyfin.Plugin.SashimiLists.Core.Wrapped;
using Xunit;

namespace Jellyfin.Plugin.SashimiLists.Core.Tests.Wrapped;

public class WrappedCalculatorTests
{
    private static readonly TimeZoneInfo Denver = TimeZoneInfo.FindSystemTimeZoneById("America/Denver");
    private static readonly Guid ShowA = Guid.NewGuid();

    private static int _n;

    private static DateTimeOffset At(int month, int day, int hour, int minute = 0) =>
        new(2026, month, day, hour, minute, 0, TimeSpan.FromHours(month is >= 4 and <= 10 ? -6 : -7));

    private static PlayRecord Ep(Guid? show, string? showName, DateTimeOffset start, double watched = 1200, string[]? genres = null, Guid? item = null, double runtime = 1200)
    {
        var n = ++_n;
        return new PlayRecord(
            $"k{n}", PlayKind.Episode, start, start.AddSeconds(watched), null, null, watched, runtime,
            item ?? Guid.NewGuid(), "Ep", null, show, showName, 1, n, genres ?? [], new Dictionary<string, string>());
    }

    private static PlayRecord Mv(string title, DateTimeOffset start, double watched = 6000, Guid? item = null, string[]? genres = null)
    {
        var n = ++_n;
        return new PlayRecord(
            $"k{n}", PlayKind.Movie, start, start.AddSeconds(watched), null, null, watched, 6000,
            item ?? Guid.NewGuid(), title, 2020, null, null, null, null, genres ?? [], new Dictionary<string, string>());
    }

    [Fact]
    public void PlayCountsInYearItStartedInCallerZone()
    {
        var play = Ep(ShowA, "A", At(12, 31, 23, 50));
        Assert.Equal(1, WrappedCalculator.Compute([play], 2026, Denver).Episodes);
        Assert.Equal(0, WrappedCalculator.Compute([play], 2027, Denver).Episodes);
        Assert.Equal(0, WrappedCalculator.Compute([play], 2026, TimeZoneInfo.Utc).Episodes);
        Assert.Equal(1, WrappedCalculator.Compute([play], 2027, TimeZoneInfo.Utc).Episodes);
    }

    [Fact]
    public void EpisodesCountRewatches()
    {
        var item = Guid.NewGuid();
        var stats = WrappedCalculator.Compute(
            [Ep(ShowA, "A", At(3, 1, 20), item: item), Ep(ShowA, "A", At(5, 1, 20), item: item)], 2026, Denver);
        Assert.Equal(2, stats.Episodes);
        Assert.Equal(2, stats.ShowOfYear!.Episodes);
    }

    [Fact]
    public void MoviesAreDistinct()
    {
        var item = Guid.NewGuid();
        var stats = WrappedCalculator.Compute(
            [Mv("M", At(3, 1, 20), item: item), Mv("M", At(5, 1, 20), item: item), Mv("N", At(5, 2, 20))], 2026, Denver);
        Assert.Equal(2, stats.Movies);
    }

    [Fact]
    public void MovieOfYearByPlaysThenSeconds()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var stats = WrappedCalculator.Compute(
            [
                Mv("A", At(3, 1, 20), item: a), Mv("A", At(4, 1, 20), item: a),
                Mv("B", At(3, 2, 20), item: b), Mv("C", At(3, 3, 20), watched: 6500, item: c),
            ],
            2026,
            Denver);
        Assert.Equal("A", stats.MovieOfYear!.Name);
        Assert.Equal(2, stats.MovieOfYear.Plays);

        var tie = WrappedCalculator.Compute(
            [Mv("B", At(3, 2, 20), watched: 3500, item: b), Mv("C", At(3, 3, 20), watched: 3600, item: c)], 2026, Denver);
        Assert.Equal("C", tie.MovieOfYear!.Name);
    }

    [Fact]
    public void TopShowsMaxFiveBySeconds()
    {
        var plays = Enumerable.Range(1, 7)
            .Select(i => Ep(Guid.NewGuid(), $"S{i}", At(3, i, 20), watched: 100 * i, runtime: 100 * i))
            .ToList();
        var stats = WrappedCalculator.Compute(plays, 2026, Denver);
        Assert.Equal(5, stats.TopShows.Count);
        Assert.Equal(["S7", "S6", "S5", "S4", "S3"], stats.TopShows.Select(s => s.Name));
        Assert.Equal("S7", stats.ShowOfYear!.Name);
    }

    [Fact]
    public void TopGenreFromFirstGenreBySeconds()
    {
        var stats = WrappedCalculator.Compute(
            [
                Ep(ShowA, "A", At(3, 1, 20), watched: 1000, genres: ["Drama", "Comedy"], runtime: 1000),
                Ep(ShowA, "A", At(3, 2, 20), watched: 1000, genres: ["Drama", "Comedy"], runtime: 1000),
                Ep(ShowA, "A", At(3, 3, 20), watched: 1500, genres: ["Comedy", "Drama"], runtime: 1500),
            ],
            2026,
            Denver);
        Assert.Equal("Drama", stats.TopGenre!.Name);
        Assert.Equal(2000, stats.TopGenre.Seconds);
    }

    [Theory]
    [InlineData(21, "prime_time")]
    [InlineData(23, "night_owl")]
    [InlineData(4, "night_owl")]
    [InlineData(6, "early_bird")]
    [InlineData(12, "daytime")]
    public void ViewerTypeBuckets(int hour, string expected)
    {
        var stats = WrappedCalculator.Compute(
            [Ep(ShowA, "A", At(3, 1, hour), watched: 2000, runtime: 2000), Ep(ShowA, "A", At(3, 2, 18), watched: 100, runtime: 100)],
            2026,
            Denver);
        Assert.Equal(expected, stats.ViewerType);
        Assert.Equal(hour, stats.PeakHour);
    }

    [Fact]
    public void StreakNeeds600SecondsADay()
    {
        var stats = WrappedCalculator.Compute(
            [
                Ep(ShowA, "A", At(3, 1, 20), watched: 700, runtime: 700),
                Ep(ShowA, "A", At(3, 2, 20), watched: 700, runtime: 700),
                Ep(ShowA, "A", At(3, 3, 20), watched: 500, runtime: 500),
                Ep(ShowA, "A", At(3, 4, 20), watched: 700, runtime: 700),
                Ep(ShowA, "A", At(3, 5, 20), watched: 700, runtime: 700),
                Ep(ShowA, "A", At(3, 6, 20), watched: 800, runtime: 800),
                Ep(ShowA, "A", At(3, 7, 20), watched: 700, runtime: 700),
            ],
            2026,
            Denver);
        Assert.Equal(4, stats.LongestStreakDays);
        Assert.Equal(new DateOnly(2026, 3, 6), stats.BiggestDay!.Date);
    }

    [Fact]
    public void SnapshotOnlyPlayStillCounts()
    {
        var play = Ep(null, "Gone Show", At(3, 1, 20)) with { ItemId = null };
        var stats = WrappedCalculator.Compute([play], 2026, Denver);
        Assert.Null(stats.TopShows.Single().Id);
        Assert.Equal("Gone Show", stats.TopShows.Single().Name);
        Assert.Equal(1, stats.Episodes);
    }

    [Fact]
    public void NotEligibleUnderAnHour()
    {
        Assert.False(WrappedCalculator.Compute([Ep(ShowA, "A", At(3, 1, 20), watched: 3599, runtime: 3599)], 2026, Denver).Eligible);
        Assert.True(WrappedCalculator.Compute([Ep(ShowA, "A", At(3, 1, 20), watched: 3600, runtime: 3600)], 2026, Denver).Eligible);
    }

    [Fact]
    public void SinceIsFirstLocalPlayDate()
    {
        var stats = WrappedCalculator.Compute(
            [Ep(ShowA, "A", At(6, 9, 20)), Ep(ShowA, "A", At(2, 3, 23, 30))], 2026, Denver);
        Assert.Equal(new DateOnly(2026, 2, 3), stats.Since);
    }

    [Fact]
    public void SinceIgnoresSittingsUnderAMinute()
    {
        var stats = WrappedCalculator.Compute(
            [Ep(ShowA, "A", At(6, 9, 20)), Ep(ShowA, "A", At(2, 3, 20), watched: 30)], 2026, Denver);
        Assert.Equal(new DateOnly(2026, 6, 9), stats.Since);
        Assert.Null(WrappedCalculator.Compute([Ep(ShowA, "A", At(2, 3, 20), watched: 30)], 2026, Denver).Since);
    }

    [Fact]
    public void MatchedAndUnmatchedPlaysOfOneShowAreOneShow()
    {
        var stats = WrappedCalculator.Compute(
            [
                Ep(ShowA, "Show A", At(3, 1, 20), watched: 1000),
                Ep(null, "show a", At(3, 2, 20), watched: 1500, runtime: 2000) with { ItemId = null },
            ],
            2026,
            Denver);
        var show = Assert.Single(stats.TopShows);
        Assert.Equal(ShowA.ToString("N"), show.Id);
        Assert.Equal(2500, show.Seconds);
        Assert.Equal(2, show.Episodes);
    }

    [Fact]
    public void ShowIdComesFromAnyPlayInTheGroup()
    {
        var stats = WrappedCalculator.Compute(
            [
                Ep(null, "Show A", At(3, 1, 20), watched: 1000) with { ItemId = null },
                Ep(ShowA, "Show A", At(3, 2, 20), watched: 1500),
            ],
            2026,
            Denver);
        Assert.Equal(ShowA.ToString("N"), Assert.Single(stats.TopShows).Id);
    }

    [Fact]
    public void AmbiguousShowNameIsNotGuessed()
    {
        var stats = WrappedCalculator.Compute(
            [
                Ep(Guid.NewGuid(), "The Office", At(3, 1, 20)),
                Ep(Guid.NewGuid(), "The Office", At(3, 2, 20)),
                Ep(null, "The Office", At(3, 3, 20)) with { ItemId = null },
            ],
            2026,
            Denver);
        Assert.Equal(3, stats.TopShows.Count);
    }

    [Fact]
    public void EpisodeWithoutShowIsCountedButNotRanked()
    {
        var stats = WrappedCalculator.Compute(
            [Ep(null, null, At(3, 1, 20)) with { ItemId = null, Title = "Mystery Pilot" }], 2026, Denver);
        Assert.Empty(stats.TopShows);
        Assert.Null(stats.ShowOfYear);
        Assert.Equal(1, stats.Episodes);
        Assert.Equal(1200, stats.TotalSeconds);
    }

    [Fact]
    public void MatchedAndUnmatchedPlaysOfOneMovieAreOneMovie()
    {
        var item = Guid.NewGuid();
        var stats = WrappedCalculator.Compute(
            [Mv("Dune", At(3, 1, 20), item: item), Mv("dune", At(5, 1, 20)) with { ItemId = null }], 2026, Denver);
        Assert.Equal(1, stats.Movies);
        Assert.Equal(2, stats.MovieOfYear!.Plays);
        Assert.Equal(item.ToString("N"), stats.MovieOfYear.Id);
    }

    [Fact]
    public void ImportedSittingResumesRecordedEpisode()
    {
        var item = Guid.NewGuid();
        var recorded = Ep(ShowA, "Show A", At(3, 1, 20), watched: 500, item: item)
            with { Title = "Pilot", Season = 1, Episode = 1, StartPositionSeconds = 0, EndPositionSeconds = 500 };
        var imported = Ep(null, "Show A", At(3, 2, 20), watched: 500)
            with { ItemId = null, Title = "Pilot", Season = 1, Episode = 1, EndPositionSeconds = 1000 };
        var stats = WrappedCalculator.Compute([recorded, imported], 2026, Denver);
        Assert.Equal(1, stats.Episodes);
    }

    [Fact]
    public void EmptyInputGivesEmptyStats()
    {
        var stats = WrappedCalculator.Compute([], 2026, Denver);
        Assert.Null(stats.Since);
        Assert.Null(stats.ViewerType);
        Assert.Empty(stats.TopShows);
        Assert.False(stats.Eligible);
    }
}
