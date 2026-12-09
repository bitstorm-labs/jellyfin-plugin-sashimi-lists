namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

/// <summary>One watch-through of a title: one or more resumed sittings.</summary>
public sealed record Viewing(PlayRecord First, double Seconds, bool Counted);

public static class Viewings
{
    private const double MinSittingSeconds = 60;
    private const double ResumeToleranceSeconds = 300;
    private const double RuntimeCap = 1.1;
    private const double CountedFraction = 0.5;
    private static readonly TimeSpan MergeWindow = TimeSpan.FromDays(7);

    /// <summary>Watched seconds, capped at 110% of runtime when the runtime is known.</summary>
    public static double SittingSeconds(PlayRecord p) =>
        p.RuntimeSeconds is > 0 ? Math.Min(p.WatchedSeconds, RuntimeCap * p.RuntimeSeconds.Value) : p.WatchedSeconds;

    public static IReadOnlyList<Viewing> Merge(IEnumerable<PlayRecord> plays)
    {
        var result = new List<Viewing>();
        var groups = plays
            .Where(p => SittingSeconds(p) >= MinSittingSeconds)
            .GroupBy(p => p.ItemKey);

        foreach (var group in groups)
        {
            PlayRecord? first = null;
            PlayRecord? prev = null;
            double seconds = 0;

            foreach (var s in group.OrderBy(p => p.StartedAt))
            {
                if (first is not null && prev is not null && Continues(prev, s))
                {
                    seconds += SittingSeconds(s);
                }
                else
                {
                    if (first is not null)
                    {
                        result.Add(Close(first, seconds));
                    }

                    first = s;
                    seconds = SittingSeconds(s);
                }

                prev = s;
            }

            if (first is not null)
            {
                result.Add(Close(first, seconds));
            }
        }

        return result.OrderBy(v => v.First.StartedAt).ToList();
    }

    private static Viewing Close(PlayRecord first, double seconds) =>
        new(first, seconds, first.RuntimeSeconds is > 0 && seconds >= CountedFraction * first.RuntimeSeconds.Value);

    private static bool Continues(PlayRecord prev, PlayRecord next)
    {
        if (prev.EndPositionSeconds is not { } prevEnd || next.StartedAt - prev.EndedAt > MergeWindow)
        {
            return false;
        }

        return next.StartPositionSeconds is { } start
            ? Math.Abs(start - prevEnd) <= ResumeToleranceSeconds
            : next.EndPositionSeconds > prevEnd;
    }
}
