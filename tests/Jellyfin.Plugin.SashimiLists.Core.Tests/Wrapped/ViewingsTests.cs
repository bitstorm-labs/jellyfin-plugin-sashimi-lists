using Jellyfin.Plugin.SashimiLists.Core.Wrapped;
using Xunit;

namespace Jellyfin.Plugin.SashimiLists.Core.Tests.Wrapped;

public class ViewingsTests
{
    private static readonly Guid Item = Guid.NewGuid();
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 20, 0, 0, TimeSpan.Zero);

    private static PlayRecord P(
        string key,
        DateTimeOffset start,
        double? startPos,
        double? endPos,
        double watched,
        double? runtime = 3000,
        Guid? item = null) =>
        new(
            key,
            PlayKind.Movie,
            start,
            start.AddSeconds(watched),
            startPos,
            endPos,
            watched,
            runtime,
            item ?? Item,
            "Title",
            2020,
            null,
            null,
            null,
            null,
            Array.Empty<string>(),
            new Dictionary<string, string>());

    [Fact]
    public void TwoSittingsResumingMergeAndCount()
    {
        var a = P("a", T0, 0, 900, 900);
        var b = P("b", T0.AddDays(1), 900, 2100, 1200);
        var v = Assert.Single(Viewings.Merge(new[] { b, a }));
        Assert.Equal("a", v.First.Key);
        Assert.Equal(2100, v.Seconds);
        Assert.True(v.Counted);
    }

    [Fact]
    public void GapOver7DaysIsNewViewing()
    {
        var a = P("a", T0, 0, 2400, 2400);
        var b = P("b", T0.AddDays(8), 2400, 2800, 400);
        Assert.Equal(2, Viewings.Merge(new[] { a, b }).Count);
    }

    [Fact]
    public void RestartFromZeroIsRewatch()
    {
        var a = P("a", T0, 0, 2400, 2400);
        var b = P("b", T0.AddDays(1), 0, 2000, 2000);
        var vs = Viewings.Merge(new[] { a, b });
        Assert.Equal(2, vs.Count);
        Assert.All(vs, v => Assert.True(v.Counted));
    }

    [Fact]
    public void ShortSittingIgnored()
    {
        Assert.Empty(Viewings.Merge(new[] { P("a", T0, 0, 59, 59) }));
        Assert.Single(Viewings.Merge(new[] { P("a", T0, 0, 60, 60) }));
    }

    [Fact]
    public void SecondsCappedAt110PercentOfRuntime()
    {
        var p = P("a", T0, 0, 3000, 9000, 3000);
        Assert.Equal(3300, Viewings.SittingSeconds(p), 6);
        var v = Assert.Single(Viewings.Merge(new[] { p }));
        Assert.Equal(3300, v.Seconds, 6);
    }

    [Fact]
    public void ImportedWithoutStartMergesWhenEndAdvances()
    {
        var a = P("a", T0, null, 1000, 1000);
        var b = P("b", T0.AddDays(2), null, 2000, 1000);
        var c = P("c", T0.AddDays(3), null, 500, 500);
        var vs = Viewings.Merge(new[] { a, b, c });
        Assert.Equal(2, vs.Count);
        Assert.Equal(2000, vs[0].Seconds);
        Assert.Equal("c", vs[1].First.Key);
    }

    [Fact]
    public void UnknownRuntimeNeverCounted()
    {
        var p = P("a", T0, 0, 5000, 5000, null);
        var v = Assert.Single(Viewings.Merge(new[] { p }));
        Assert.Equal(5000, v.Seconds);
        Assert.False(v.Counted);
        Assert.Equal(5000, Viewings.SittingSeconds(p));
    }

    [Fact]
    public void PreviousWithoutEndPositionDoesNotMerge()
    {
        var a = P("a", T0, 0, null, 1000);
        var b = P("b", T0.AddDays(1), 1000, 2000, 1000);
        Assert.Equal(2, Viewings.Merge(new[] { a, b }).Count);
    }

    [Fact]
    public void DifferentItemsStaySeparate()
    {
        var a = P("a", T0, 0, 900, 900);
        var b = P("b", T0.AddHours(1), 900, 1800, 900, 3000, Guid.NewGuid());
        Assert.Equal(2, Viewings.Merge(new[] { a, b }).Count);
    }
}
