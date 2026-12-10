using Jellyfin.Plugin.SashimiLists.Core.Wrapped;

namespace Jellyfin.Plugin.SashimiLists.Core.Tests.Wrapped;

public sealed class PlayStoreTests : IDisposable
{
    private static readonly Guid Alice = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid Bob = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sashimi-plays-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static PlayRecord Play(string key, DateTimeOffset? at = null)
    {
        var start = at ?? new DateTimeOffset(2026, 5, 1, 20, 0, 0, TimeSpan.Zero);
        return new PlayRecord(
            key, PlayKind.Movie, start, start.AddHours(2), 0, 7200, 7200, 7200,
            Guid.NewGuid(), "Dune", 2021, null, null, null, null,
            ["Sci-Fi"], new Dictionary<string, string> { ["Tmdb"] = "438631" });
    }

    [Fact]
    public void FilesLiveDirectlyUnderTheRoot()
    {
        var store = new FilePlayStore(_dir);
        store.Add(Alice, Play("jf:1"));
        store.MarkCutOver(DateTimeOffset.UtcNow);
        Assert.True(File.Exists(Path.Combine(_dir, Alice.ToString("N"), "2026.json")));
        Assert.True(File.Exists(Path.Combine(_dir, "cutover.json")));
    }

    [Fact]
    public void YearsListsTheUtcYearFilesNewestFirst()
    {
        var store = new FilePlayStore(_dir);
        Assert.Empty(store.Years(Alice));
        store.Add(Alice, Play("jf:a", new DateTimeOffset(2024, 3, 1, 0, 0, 0, TimeSpan.Zero)));
        store.Add(Alice, Play("jf:b", new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero)));
        File.WriteAllText(Path.Combine(_dir, Alice.ToString("N"), "2025.json.corrupt-20261201000000"), "x");
        Assert.Equal(new[] { 2026, 2024 }, store.Years(Alice));
    }

    [Fact]
    public void AddSkipsDuplicateKeys()
    {
        var store = new FilePlayStore(_dir);
        Assert.True(store.Add(Alice, Play("jf:1")));
        Assert.False(store.Add(Alice, Play("jf:1")));
        Assert.Single(store.Read(Alice, 2026));
    }

    [Fact]
    public void AddManyReturnsNewCount()
    {
        var store = new FilePlayStore(_dir);
        store.Add(Alice, Play("jf:1"));
        var added = store.AddMany(Alice, [Play("jf:1"), Play("jf:2"), Play("jf:3")]);
        Assert.Equal(2, added);
        Assert.Equal(3, store.Read(Alice, 2026).Count);
    }

    [Fact]
    public void ReadSpansNeighbourYears()
    {
        var store = new FilePlayStore(_dir);
        store.Add(Alice, Play("jf:ny", new DateTimeOffset(2027, 1, 1, 3, 0, 0, TimeSpan.Zero)));
        Assert.Single(store.Read(Alice, 2026));
        Assert.Empty(store.Read(Alice, 2029));
    }

    [Fact]
    public void CutOverSetOnce()
    {
        var store = new FilePlayStore(_dir);
        Assert.Null(store.CutOver);
        var t1 = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        store.MarkCutOver(t1);
        store.MarkCutOver(t1.AddDays(5));
        Assert.Equal(t1, store.CutOver);
        Assert.Equal(t1, new FilePlayStore(_dir).CutOver);
    }

    [Fact]
    public void ConcurrentAppendsAllLand()
    {
        var store = new FilePlayStore(_dir);
        Parallel.For(0, 200, i => store.Add(Alice, Play("jf:" + i)));
        Assert.Equal(200, store.Read(Alice, 2026).Count);
    }

    [Fact]
    public void UsersAreSeparate()
    {
        var store = new FilePlayStore(_dir);
        store.Add(Alice, Play("jf:a"));
        Assert.Empty(store.Read(Bob, 2026));
    }

    [Fact]
    public void RoundTripsAllFieldsAndItemKey()
    {
        var store = new FilePlayStore(_dir);
        var p = Play("jf:rt");
        store.Add(Alice, p);
        var r = Assert.Single(new FilePlayStore(_dir).Read(Alice, 2026));
        Assert.Equal(p.ItemId, r.ItemId);
        Assert.Equal(["Sci-Fi"], r.Genres);
        Assert.Equal("438631", r.ProviderIds["Tmdb"]);
        Assert.Equal(p.ItemId!.Value.ToString("N"), r.ItemKey);
        Assert.Equal("mv:Dune|2021", (p with { ItemId = null }).ItemKey);
        Assert.Equal("ep:Show|1|2|Dune", (p with { ItemId = null, Kind = PlayKind.Episode, SeriesName = "Show", Season = 1, Episode = 2 }).ItemKey);
    }

    [Fact]
    public void UnnumberedEpisodesKeepSeparateKeys()
    {
        var ep = Play("jf:e") with { ItemId = null, Kind = PlayKind.Episode, SeriesName = "Show" };
        Assert.NotEqual(ep.ItemKey, (ep with { Title = "Another" }).ItemKey);
    }

    [Fact]
    public void KeyShiftingAcrossYearBoundaryIsNotStoredTwice()
    {
        var store = new FilePlayStore(_dir);
        var dec = new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero);
        var jan = new DateTimeOffset(2027, 1, 1, 0, 30, 0, TimeSpan.Zero);
        Assert.True(store.Add(Alice, Play("imp:1", dec)));
        Assert.False(store.Add(Alice, Play("imp:1", jan)));
        Assert.Single(store.Read(Alice, 2026));

        Assert.Equal(1, store.AddMany(Bob, [Play("imp:2", dec), Play("imp:2", jan)]));
        Assert.Single(store.Read(Bob, 2026));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void EmptyKeyIsRejected(string? key)
    {
        var store = new FilePlayStore(_dir);
        Assert.Throws<ArgumentException>(() => store.Add(Alice, Play(key!)));
        Assert.Throws<ArgumentException>(() => store.AddMany(Alice, [Play(key!)]));
    }
}
