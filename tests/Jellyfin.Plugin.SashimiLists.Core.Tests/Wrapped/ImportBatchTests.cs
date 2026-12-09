using Jellyfin.Plugin.SashimiLists.Core.Wrapped;

namespace Jellyfin.Plugin.SashimiLists.Core.Tests.Wrapped;

public sealed class ImportBatchTests
{
    private static readonly Guid User = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");

    private static ImportPlayDto Dto(
        string? kind = "Episode", string? userId = "aaaaaaaa-0000-0000-0000-000000000001", double watched = 600,
        DateTimeOffset? started = null, string sourceId = "s1", string source = "plex", string? itemId = null)
        => new(source, sourceId, userId, kind, started ?? new DateTimeOffset(2026, 3, 1, 20, 0, 0, TimeSpan.Zero),
            watched, 1200, 600, itemId, "Title", 2020, null, "Show", 1, 2, new List<string> { "Drama" }, null);

    private static (List<(Guid User, PlayRecord Play)> Accepted, List<string> Rejected) Run(IEnumerable<ImportPlayDto> p, DateTimeOffset? cut = null)
        => ImportBatch.Validate(p, id => id == User, cut);

    [Fact]
    public void AcceptsValidPlay()
    {
        var (acc, rej) = Run(new[] { Dto(itemId: "bbbbbbbb000000000000000000000002") });
        Assert.Empty(rej);
        var (u, p) = Assert.Single(acc);
        Assert.Equal(User, u);
        Assert.Equal("plex:s1", p.Key);
        Assert.Equal(PlayKind.Episode, p.Kind);
        Assert.Equal(p.StartedAt.AddSeconds(600), p.EndedAt);
        Assert.Null(p.StartPositionSeconds);
        Assert.NotNull(p.ItemId);
        Assert.Equal(new[] { "Drama" }, p.Genres);
    }

    [Fact]
    public void RejectsUnknownUser()
    {
        var (acc, rej) = ImportBatch.Validate(new[] { Dto(userId: "bbbbbbbb-0000-0000-0000-000000000002"), Dto(userId: "nope", sourceId: "s2") }, id => id == User, null);
        Assert.Empty(acc);
        Assert.Equal(new[] { "s1: unknown user", "s2: unknown user" }, rej);
    }

    [Fact]
    public void RejectsAfterCutOver()
    {
        var cut = new DateTimeOffset(2026, 3, 1, 20, 0, 0, TimeSpan.Zero);
        var (acc, rej) = Run(new[] { Dto(started: cut), Dto(started: cut.AddSeconds(-1), sourceId: "s2") }, cut);
        Assert.Equal("plex:s2", Assert.Single(acc).Play.Key);
        Assert.Single(rej);
    }

    [Fact]
    public void RejectsTrailer()
    {
        var (acc, rej) = Run(new[] { Dto(kind: "Trailer") });
        Assert.Empty(acc);
        Assert.Contains("kind", Assert.Single(rej));
    }

    [Fact]
    public void NullKindOrUserIsRejectedPerPlayNotThrown()
    {
        var (acc, rej) = Run(new[] { Dto(kind: null, sourceId: "k"), Dto(userId: null, sourceId: "u"), Dto(sourceId: "ok") });
        Assert.Single(acc);
        Assert.Equal(2, rej.Count);
        Assert.Contains(rej, r => r.StartsWith("k:", StringComparison.Ordinal));
        Assert.Contains(rej, r => r.StartsWith("u:", StringComparison.Ordinal));
    }

    [Fact]
    public void KindIsCaseInsensitive()
    {
        Assert.Single(Run(new[] { Dto(kind: "movie") }).Accepted);
    }

    [Fact]
    public void RejectsBadWatchedAndEmptyIds()
    {
        var (acc, rej) = Run(new[]
        {
            Dto(watched: -1), Dto(watched: double.NaN, sourceId: "s3"), Dto(sourceId: ""), Dto(source: " ", sourceId: "s5"),
        });
        Assert.Empty(acc);
        Assert.Equal(4, rej.Count);
    }

    [Fact]
    public void TooManyRejectsBatch()
    {
        var plays = Enumerable.Range(0, 5001).Select(i => Dto(sourceId: "s" + i)).ToList();
        var (acc, rej) = Run(plays);
        Assert.Empty(acc);
        Assert.Equal("too many", Assert.Single(rej));
        Assert.Single(Run(plays.Take(5000).Take(1)).Accepted);
        Assert.Equal(5000, Run(plays.Take(5000)).Accepted.Count);
    }

    [Fact]
    public void RejectsHugeWatchedAndOverflowingStartWithoutFailingBatch()
    {
        var (acc, rej) = Run(new[]
        {
            Dto(watched: 1e300),
            Dto(watched: 86401, sourceId: "s2"),
            Dto(started: DateTimeOffset.MaxValue.AddSeconds(-10), watched: 600, sourceId: "s3"),
            Dto(watched: 86400, sourceId: "s4"),
        });
        Assert.Equal("plex:s4", Assert.Single(acc).Play.Key);
        Assert.Equal(3, rej.Count);
        Assert.Equal("s1: invalid watchedSeconds", rej[0]);
        Assert.Equal("s3: invalid startedAt", rej[2]);
    }

    [Fact]
    public void NullElementIsRejectedNotThrown()
    {
        var (acc, rej) = Run(new ImportPlayDto[] { null!, Dto() });
        Assert.Single(acc);
        Assert.Equal("<null>: missing play", Assert.Single(rej));
    }
}
