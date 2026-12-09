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
        foreach (var user in e.Users)
        {
            _tracker.Started(PlayKeys.Tracker(e.PlaySessionId, e.Session?.Id, itemId, user.Id), user.Id, itemId, startPos, now);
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

        // Pair on the event thread, so a fast restart of the same item can't claim the old sitting.
        var sittings = new List<(Guid UserId, string Key, DateTimeOffset StartedAt, double StartPos)>();
        foreach (var user in e.Users)
        {
            if (_tracker.Stopped(PlayKeys.Tracker(e.PlaySessionId, e.Session?.Id, item.Id, user.Id)) is { } s)
            {
                sittings.Add((user.Id, PlayKeys.Record(e.PlaySessionId, e.Session?.Id, item.Id, user.Id, s.StartedAt), s.StartedAt, s.StartPos));
            }
        }

        if (sittings.Count == 0)
        {
            return;
        }

        // Off the event thread: the store writes files.
        _ = Task.Run(() =>
        {
            foreach (var sitting in sittings)
            {
                try
                {
                    var span = Math.Max(0, (now - sitting.StartedAt).TotalSeconds);
                    var watched = endPos is { } end ? Math.Max(0, Math.Min(span, end - sitting.StartPos)) : 0;
                    var record = Snapshot(sitting.Key, item, sitting.StartedAt, now, sitting.StartPos, endPos, watched);
                    _store.MarkCutOver(now);
                    _store.Add(sitting.UserId, record);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        "Recording a play for user {UserId} failed: {Error}",
                        sitting.UserId.ToString("N"),
                        ex.GetType().Name);
                }
            }
        });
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

    private static double? Seconds(long? ticks) => ticks is { } t ? t / TicksPerSecond : null;
}
