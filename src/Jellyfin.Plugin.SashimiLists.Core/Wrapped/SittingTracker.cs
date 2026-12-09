namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

/// <summary>
/// Pairs a playback start with its stop by play session id. Thread-safe. Sittings left
/// open for more than a day (a stop the server never sent) are dropped on the next start.
/// </summary>
public sealed class SittingTracker
{
    private static readonly TimeSpan MaxOpen = TimeSpan.FromHours(24);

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

    /// <summary>The open sitting for this session, forgotten as it is returned. Null when none.</summary>
    public (Guid UserId, DateTimeOffset StartedAt, double StartPos)? Stopped(string playSessionId)
    {
        lock (_lock)
        {
            return _open.Remove(playSessionId, out var s) ? (s.UserId, s.StartedAt, s.StartPos) : null;
        }
    }

    private readonly record struct Sitting(Guid UserId, Guid ItemId, DateTimeOffset StartedAt, double StartPos);
}
