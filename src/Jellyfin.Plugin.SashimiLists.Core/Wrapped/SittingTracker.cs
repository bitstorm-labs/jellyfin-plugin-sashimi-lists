namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

/// <summary>
/// Pairs a playback start with its stop by play session id, remembering the latest progress
/// position in between. Thread-safe: Jellyfin may raise session events on pool threads, so
/// a stop can race its own start or progress; a stop or progress for an unknown session is
/// ignored. Sittings left open for more than a day (a stop the server never sent) are
/// dropped on the next start.
/// </summary>
public sealed class SittingTracker
{
    private static readonly TimeSpan MaxOpen = TimeSpan.FromHours(24);

    // Some clients report a resumed play as starting at 0, then seek to the resume point.
    private const double ZeroStartSeconds = 5;
    private static readonly TimeSpan ResumeSeekWindow = TimeSpan.FromSeconds(120);
    private const double ResumeSeekMinSeconds = 120;

    private readonly Dictionary<string, Sitting> _open = new(StringComparer.Ordinal);
    private readonly object _lock = new();

    public void Started(string playSessionId, Guid userId, Guid itemId, double positionSeconds, DateTimeOffset at)
    {
        ArgumentException.ThrowIfNullOrEmpty(playSessionId);
        lock (_lock)
        {
            foreach (var stale in _open.Where(kv => at - kv.Value.StartedAt > MaxOpen).Select(kv => kv.Key).ToList())
            {
                _open.Remove(stale);
            }

            // A repeated start for the same session keeps the first one: the sitting began then.
            _open.TryAdd(playSessionId, new Sitting(userId, itemId, at, positionSeconds));
        }
    }

    /// <summary>
    /// Remembers the latest position of an open sitting. When the sitting claimed to start at
    /// (about) 0 and its first progress, within 2 minutes of the start, is past 2 minutes,
    /// the client seeked to a resume point: that position becomes the start.
    /// </summary>
    public void Progress(string playSessionId, double positionSeconds, DateTimeOffset at)
    {
        if (string.IsNullOrEmpty(playSessionId))
        {
            return;
        }

        lock (_lock)
        {
            if (!_open.TryGetValue(playSessionId, out var s))
            {
                return;
            }

            if (s.LastPos is null
                && s.StartPos < ZeroStartSeconds
                && at - s.StartedAt <= ResumeSeekWindow
                && positionSeconds > ResumeSeekMinSeconds)
            {
                s.StartPos = positionSeconds;
            }

            s.LastPos = positionSeconds;
        }
    }

    /// <summary>
    /// The open sitting for this session, forgotten as it is returned. Null when none.
    /// <c>LastPos</c> is the latest progress position, null when no progress arrived.
    /// </summary>
    public (Guid UserId, DateTimeOffset StartedAt, double StartPos, double? LastPos)? Stopped(string playSessionId)
    {
        if (string.IsNullOrEmpty(playSessionId))
        {
            return null;
        }

        lock (_lock)
        {
            return _open.Remove(playSessionId, out var s) ? (s.UserId, s.StartedAt, s.StartPos, s.LastPos) : null;
        }
    }

    // Mutable, and only touched under _lock.
    private sealed class Sitting(Guid userId, Guid itemId, DateTimeOffset startedAt, double startPos)
    {
        public Guid UserId { get; } = userId;

        public Guid ItemId { get; } = itemId;

        public DateTimeOffset StartedAt { get; } = startedAt;

        public double StartPos { get; set; } = startPos;

        public double? LastPos { get; set; }
    }
}
