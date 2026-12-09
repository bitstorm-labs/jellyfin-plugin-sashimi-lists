using System.Globalization;

namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

/// <summary>Keys for plays the plugin records from session events.</summary>
public static class PlayKeys
{
    /// <summary>
    /// Pairs a start with its stop: <c>jf:{playSessionId}:{userId:N}</c>, or, when the client
    /// sent no play session id, <c>jf:{sessionId}-{itemId:N}:{userId:N}</c>. Never empty.
    /// </summary>
    public static string Tracker(string? playSessionId, string? sessionId, Guid itemId, Guid userId) =>
        "jf:" + Session(playSessionId, sessionId, itemId) + ":" + userId.ToString("N", CultureInfo.InvariantCulture);

    /// <summary>
    /// The stored record's key. Same as <see cref="Tracker"/> for a play session id. On the
    /// fallback the device session id repeats across rewatches of the same item, so the
    /// sitting's start is appended; otherwise the store would drop the rewatch as a duplicate.
    /// </summary>
    public static string Record(string? playSessionId, string? sessionId, Guid itemId, Guid userId, DateTimeOffset startedAt)
    {
        var key = Tracker(playSessionId, sessionId, itemId, userId);
        return string.IsNullOrEmpty(playSessionId)
            ? key + ":" + startedAt.UtcTicks.ToString(CultureInfo.InvariantCulture)
            : key;
    }

    private static string Session(string? playSessionId, string? sessionId, Guid itemId) =>
        !string.IsNullOrEmpty(playSessionId)
            ? playSessionId
            : (string.IsNullOrEmpty(sessionId) ? "nosession" : sessionId) + "-" + itemId.ToString("N", CultureInfo.InvariantCulture);
}
