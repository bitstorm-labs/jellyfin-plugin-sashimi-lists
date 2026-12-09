using System.Globalization;
using Jellyfin.Plugin.SashimiLists.Core.Watchlist;
using Jellyfin.Plugin.SashimiLists.Core.Wrapped;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Session;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SashimiLists.Wrapped;

/// <summary>
/// Records one <see cref="PlayRecord"/> per user for every movie or episode sitting:
/// a playback start paired with its stop.
/// </summary>
public sealed class PlaybackRecorder : IHostedService
{
    private const double TicksPerSecond = 10_000_000d;

    private readonly ISessionManager _sessionManager;
    private readonly IPlayStore _store;
    private readonly SittingTracker _tracker;
    private readonly IClock _clock;
    private readonly ILogger<PlaybackRecorder> _logger;

    public PlaybackRecorder(
        ISessionManager sessionManager,
        IPlayStore store,
        SittingTracker tracker,
        IClock clock,
        ILogger<PlaybackRecorder> logger)
    {
        _sessionManager = sessionManager;
        _store = store;
        _tracker = tracker;
        _clock = clock;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _sessionManager.PlaybackStart += OnPlaybackStart;
        _sessionManager.PlaybackStopped += OnPlaybackStopped;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _sessionManager.PlaybackStart -= OnPlaybackStart;
        _sessionManager.PlaybackStopped -= OnPlaybackStopped;
        return Task.CompletedTask;
    }

    private void OnPlaybackStart(object? sender, PlaybackProgressEventArgs e)
    {
        if (e.Item is not (Movie or Episode) || e.Users is not { Count: > 0 })
        {
            return;
        }

        var now = _clock.Now;
        var startPos = Seconds(e.PlaybackPositionTicks) ?? 0;
        var itemId = e.Item.Id;
        var users = e.Users.Select(u => u.Id).ToList();
        var session = SessionKey(e);
        foreach (var userId in users)
        {
            _tracker.Started(TrackerKey(session, userId), userId, itemId, startPos, now);
        }
    }

    private void OnPlaybackStopped(object? sender, PlaybackStopEventArgs e)
    {
        if (e.Item is not (Movie or Episode) || e.Users is not { Count: > 0 })
        {
            return;
        }

        var now = _clock.Now;
        var item = e.Item;
        var endPos = Seconds(e.PlaybackPositionTicks);
        var users = e.Users.Select(u => u.Id).ToList();
        var session = SessionKey(e);

        // Off the event thread: the store writes files.
        _ = Task.Run(() =>
        {
            foreach (var userId in users)
            {
                try
                {
                    Record(session, userId, item, endPos, now);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        "Recording a play for user {UserId} failed: {Error}",
                        userId.ToString("N"),
                        ex.GetType().Name);
                }
            }
        });
    }

    private void Record(string session, Guid userId, BaseItem item, double? endPos, DateTimeOffset now)
    {
        if (_tracker.Stopped(TrackerKey(session, userId)) is not { } sitting)
        {
            return;
        }

        var span = Math.Max(0, (now - sitting.StartedAt).TotalSeconds);
        var watched = endPos is { } end ? Math.Max(0, Math.Min(span, end - sitting.StartPos)) : 0;

        var record = Snapshot(TrackerKey(session, userId), item, sitting.StartedAt, now, sitting.StartPos, endPos, watched);
        _store.MarkCutOver(now);
        _store.Add(userId, record);
    }

    private static PlayRecord Snapshot(
        string key,
        BaseItem item,
        DateTimeOffset startedAt,
        DateTimeOffset endedAt,
        double? startPos,
        double? endPos,
        double watched)
    {
        var episode = item as Episode;
        var genres = (episode is not null ? episode.Series?.Genres ?? episode.Genres : item.Genres) ?? [];
        return new PlayRecord(
            key,
            episode is not null ? PlayKind.Episode : PlayKind.Movie,
            startedAt,
            endedAt,
            startPos,
            endPos,
            watched,
            Seconds(item.RunTimeTicks),
            item.Id,
            item.Name ?? string.Empty,
            item.ProductionYear,
            episode is not null && episode.SeriesId != Guid.Empty ? episode.SeriesId : null,
            episode?.SeriesName,
            episode?.ParentIndexNumber,
            episode?.IndexNumber,
            [.. genres],
            new Dictionary<string, string>(item.ProviderIds ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The play session id, or session + item when the client sent none, so keys are never empty.</summary>
    private static string SessionKey(PlaybackProgressEventArgs e) =>
        !string.IsNullOrEmpty(e.PlaySessionId)
            ? e.PlaySessionId
            : (e.Session?.Id ?? "nosession") + "-" + e.Item.Id.ToString("N", CultureInfo.InvariantCulture);

    /// <summary>Doubles as the record key: one record per sitting per user.</summary>
    private static string TrackerKey(string session, Guid userId) =>
        "jf:" + session + ":" + userId.ToString("N", CultureInfo.InvariantCulture);

    private static double? Seconds(long? ticks) => ticks is { } t ? t / TicksPerSecond : null;
}
