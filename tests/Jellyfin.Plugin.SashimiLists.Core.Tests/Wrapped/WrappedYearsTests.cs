using Jellyfin.Plugin.SashimiLists.Core.Wrapped;

namespace Jellyfin.Plugin.SashimiLists.Core.Tests.Wrapped;

/// <summary>2026-12-10, owner: every year shows in the Wrapped row, during Wrapped.</summary>
public sealed class WrappedYearsTests : IDisposable
{
    private static readonly Guid Alice = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "wy-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static PlayRecord Movie(string key, DateTimeOffset start, double seconds) =>
        new(key, PlayKind.Movie, start, start.AddSeconds(seconds), 0, seconds, seconds, seconds,
            Guid.NewGuid(), "Dune", 2021, null, null, null, null, ["Sci-Fi"], new Dictionary<string, string>());

    [Fact]
    public void PastYearsAreTheEligibleOnesBeforeThisYearNewestFirst()
    {
        var store = new FilePlayStore(_dir);
        store.Add(Alice, Movie("a", new DateTimeOffset(2026, 5, 1, 20, 0, 0, TimeSpan.Zero), 7200));
        store.Add(Alice, Movie("b", new DateTimeOffset(2025, 5, 1, 20, 0, 0, TimeSpan.Zero), 7200));
        store.Add(Alice, Movie("c", new DateTimeOffset(2024, 5, 1, 20, 0, 0, TimeSpan.Zero), 600));
        store.Add(Alice, Movie("d", new DateTimeOffset(2023, 5, 1, 20, 0, 0, TimeSpan.Zero), 3600));
        Assert.Equal(new[] { 2025, 2023 }, WrappedYears.Past(store, Alice, 2026, TimeZoneInfo.Utc));
    }

    [Fact]
    public void AYearOnlyInTheNextUtcFileStillCounts()
    {
        // 03:00 UTC on 1 Jan 2025 is New Year's Eve 2024 in Denver.
        var store = new FilePlayStore(_dir);
        store.Add(Alice, Movie("a", new DateTimeOffset(2025, 1, 1, 3, 0, 0, TimeSpan.Zero), 7200));
        var denver = TimeZoneInfo.FindSystemTimeZoneById("America/Denver");
        Assert.Contains(2024, WrappedYears.Past(store, Alice, 2026, denver));
    }

    [Fact]
    public void NoHistoryNoPastYears()
    {
        Assert.Empty(WrappedYears.Past(new FilePlayStore(_dir), Alice, 2026, TimeZoneInfo.Utc));
    }
}
