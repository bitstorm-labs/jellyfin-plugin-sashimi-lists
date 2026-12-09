using Jellyfin.Plugin.SashimiLists.Core.Wrapped;
using Xunit;

namespace Jellyfin.Plugin.SashimiLists.Core.Tests.Wrapped;

public class SittingTrackerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 3, 1, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void StopWithoutStartReturnsNull()
    {
        var tracker = new SittingTracker();

        Assert.Null(tracker.Stopped("nope"));
    }

    [Fact]
    public void StopReturnsStartAndForgets()
    {
        var tracker = new SittingTracker();
        var user = Guid.NewGuid();
        tracker.Started("s1", user, Guid.NewGuid(), 120, T0);

        var sitting = tracker.Stopped("s1");

        Assert.NotNull(sitting);
        Assert.Equal(user, sitting.Value.UserId);
        Assert.Equal(T0, sitting.Value.StartedAt);
        Assert.Equal(120, sitting.Value.StartPos);
        Assert.Null(tracker.Stopped("s1"));
    }

    [Fact]
    public void StaleOpenSittingsDropped()
    {
        var tracker = new SittingTracker();
        tracker.Started("old", Guid.NewGuid(), Guid.NewGuid(), 0, T0);
        tracker.Started("new", Guid.NewGuid(), Guid.NewGuid(), 0, T0.AddHours(25));

        Assert.Null(tracker.Stopped("old"));
        Assert.NotNull(tracker.Stopped("new"));
    }
}
