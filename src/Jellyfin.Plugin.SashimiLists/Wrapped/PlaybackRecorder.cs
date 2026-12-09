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
        // Cut-over is when recording begins, before any sitting can start: a play that starts
        // later is recorded, so imports must not cover it. Write-once, so a restart keeps the
        // original moment. If the write fails here, the first recorded stop retries it.
        try
        {
            _store.MarkCutOver(_clock.Now);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Marking the Wrapped cut-over failed: {Error}", ex.GetType().Name);
        }

        _sessionManager.PlaybackStart += OnPlaybackStart;
        _sessionManager.PlaybackProgress += OnPlaybackProgress;
        _sessionManager.PlaybackStopped += OnPlaybackStopped;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _sessionManager.PlaybackStart -= OnPlaybackStart;
        _sessionManager.PlaybackProgress -= OnPlaybackProgress;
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

    private void OnPlaybackProgress(object? sender, PlaybackProgressEventArgs e)
    {
        if (e.Item is not (Movie or Episode) || e.Users is not { Count: > 0 } || Seconds(e.PlaybackPositionTicks) is not { } pos)
        {
            return;
        }

        var now = _clock.Now;
        var itemId = e.Item.Id;
        foreach (var user in e.Users)
        {
            _tracker.Progress(PlayKeys.Tracker(e.PlaySessionId, e.Session?.Id, itemId, user.Id), pos, now);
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
        var stopPos = Seconds(e.PlaybackPositionTicks);

        // Jellyfin may raise session events on pool threads, so events can arrive in any
        // order; the tracker is thread-safe and a stop with no open sitting is ignored. Pair
        // here, inside the handler, rather than in the background task below, so the sitting
        // is claimed before a quick restart of the same item can open a new one.
        var sittings = new List<(Guid UserId, string Key, DateTimeOffset StartedAt, double StartPos, double? EndPos)>();
        foreach (var user in e.Users)
        {
            if (_tracker.Stopped(PlayKeys.Tracker(e.PlaySessionId, e.Session?.Id, item.Id, user.Id)) is { } s)
            {
                // Some clients stop without a position: fall back to the last progress report.
                var endPos = stopPos ?? s.LastPos;
                if (endPos is null)
                {
                    _logger.LogInformation("Stop without position for user {UserId}; recording 0 seconds", user.Id.ToString("N"));
                }

                sittings.Add((user.Id, PlayKeys.Record(e.PlaySessionId, e.Session?.Id, item.Id, user.Id, s.StartedAt), s.StartedAt, s.StartPos, endPos));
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
                    var watched = sitting.EndPos is { } end ? Math.Max(0, Math.Min(span, end - sitting.StartPos)) : 0;
                    var record = Snapshot(sitting.Key, item, sitting.StartedAt, now, sitting.StartPos, sitting.EndPos, watched);

                    // Normally a no-op (StartAsync marked it); retries if that write failed.
                    _store.MarkCutOver(sitting.StartedAt);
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
