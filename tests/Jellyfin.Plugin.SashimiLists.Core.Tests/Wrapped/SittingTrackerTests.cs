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

    [Fact]
    public void StopCarriesLastProgressPosition()
    {
        var tracker = new SittingTracker();
        tracker.Started("s1", Guid.NewGuid(), Guid.NewGuid(), 300, T0);
        tracker.Progress("s1", 400, T0.AddSeconds(100));
        tracker.Progress("s1", 900, T0.AddSeconds(600));

        var sitting = tracker.Stopped("s1");

        Assert.Equal(900, sitting!.Value.LastPos);
        Assert.Equal(300, sitting.Value.StartPos);
    }

    [Fact]
    public void StopWithoutProgressHasNoLastPosition()
    {
        var tracker = new SittingTracker();
        tracker.Started("s1", Guid.NewGuid(), Guid.NewGuid(), 0, T0);

        Assert.Null(tracker.Stopped("s1")!.Value.LastPos);
    }

    [Fact]
    public void ProgressWithoutStartIsHarmless()
    {
        var tracker = new SittingTracker();
        tracker.Progress("nope", 100, T0);

        Assert.Null(tracker.Stopped("nope"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4.9)]
    public void EarlySeekToResumePointBecomesStart(double reportedStart)
    {
        var tracker = new SittingTracker();
        tracker.Started("s1", Guid.NewGuid(), Guid.NewGuid(), reportedStart, T0);
        tracker.Progress("s1", 1800, T0.AddSeconds(10));
        tracker.Progress("s1", 2400, T0.AddSeconds(610));

        var sitting = tracker.Stopped("s1")!.Value;

        Assert.Equal(1800, sitting.StartPos);
        Assert.Equal(2400, sitting.LastPos);
    }

    [Theory]
    [InlineData(5, 1800, 10)] // start position already real
    [InlineData(0, 120, 10)] // first progress not past 2 minutes
    [InlineData(0, 1800, 121)] // first progress too late
    public void StartKeptWhenNotAnEarlyResumeSeek(double reportedStart, double firstProgress, double afterSeconds)
    {
        var tracker = new SittingTracker();
        tracker.Started("s1", Guid.NewGuid(), Guid.NewGuid(), reportedStart, T0);
        tracker.Progress("s1", firstProgress, T0.AddSeconds(afterSeconds));

        Assert.Equal(reportedStart, tracker.Stopped("s1")!.Value.StartPos);
    }

    [Fact]
    public void OnlyTheFirstProgressCanMoveTheStart()
    {
        var tracker = new SittingTracker();
        tracker.Started("s1", Guid.NewGuid(), Guid.NewGuid(), 0, T0);
        tracker.Progress("s1", 10, T0.AddSeconds(10));
        tracker.Progress("s1", 1800, T0.AddSeconds(20));

        Assert.Equal(0, tracker.Stopped("s1")!.Value.StartPos);
    }

    [Fact]
    public void ConcurrentEventsFromThePoolPairEverySitting()
    {
        var tracker = new SittingTracker();
        var stopped = 0;
        Parallel.For(0, 2000, i =>
        {
            var key = "s" + i;
            tracker.Stopped(key); // a stop that beats its start is harmless
            tracker.Started(key, Guid.NewGuid(), Guid.NewGuid(), 0, T0);
            tracker.Progress(key, 30, T0.AddSeconds(30));
            if (tracker.Stopped(key) is { LastPos: 30 })
            {
                Interlocked.Increment(ref stopped);
            }
        });

        Assert.Equal(2000, stopped);
    }
}
