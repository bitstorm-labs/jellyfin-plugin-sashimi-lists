using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.SashimiLists.Core.Wrapped;

public interface IPlayStore
{
    /// <summary>The moment recording began; plays before it come from imports. Null until marked.</summary>
    DateTimeOffset? CutOver { get; }

    /// <summary>Stores the play unless its key is already there. True when it was new.</summary>
    bool Add(Guid userId, PlayRecord play);

    /// <summary>Stores every play whose key is new. Returns how many were new.</summary>
    int AddMany(Guid userId, IEnumerable<PlayRecord> plays);

    /// <summary>
    /// Plays from the UTC-year files <c>year-1..year+1</c>, so callers can bucket
    /// by local time zone.
    /// </summary>
    IReadOnlyList<PlayRecord> Read(Guid userId, int year);

    /// <summary>Sets <see cref="CutOver"/> the first time only.</summary>
    void MarkCutOver(DateTimeOffset at);
}

/// <summary>
/// <c>plays/{userId:N}/{year}.json</c> per user and UTC year, plus a shared
/// <c>cutover.json</c>. Same discipline as <c>FileWatchlistStore</c>: temp file then
/// move, a lock per user, Unix directories 0700 and files 0600.
/// </summary>
public sealed class FilePlayStore(string directory) : IPlayStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() },
    };

    private const UnixFileMode DirectoryMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const UnixFileMode FileMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private readonly ConcurrentDictionary<Guid, object> _locks = new();
    private readonly object _cutOverLock = new();

    public DateTimeOffset? CutOver
    {
        get
        {
            lock (_cutOverLock)
            {
                return LoadCutOver();
            }
        }
    }

    public bool Add(Guid userId, PlayRecord play) => AddMany(userId, [play]) == 1;

    public int AddMany(Guid userId, IEnumerable<PlayRecord> plays)
    {
        ArgumentNullException.ThrowIfNull(plays);
        var added = 0;
        lock (LockFor(userId))
        {
            foreach (var group in plays.GroupBy(p => p.StartedAt.UtcDateTime.Year))
            {
                var list = Load(userId, group.Key);
                var keys = new HashSet<string>(list.Select(p => p.Key), StringComparer.Ordinal);
                var before = list.Count;
                foreach (var play in group)
                {
                    if (keys.Add(play.Key))
                    {
                        list.Add(play);
                    }
                }

                if (list.Count > before)
                {
                    Save(UserDir(userId), YearPath(userId, group.Key), list);
                    added += list.Count - before;
                }
            }
        }

        return added;
    }

    public IReadOnlyList<PlayRecord> Read(Guid userId, int year)
    {
        lock (LockFor(userId))
        {
            return [.. Enumerable.Range(year - 1, 3).SelectMany(y => Load(userId, y))];
        }
    }

    public void MarkCutOver(DateTimeOffset at)
    {
        lock (_cutOverLock)
        {
            if (LoadCutOver() is not null)
            {
                return;
            }

            Save(directory, CutOverPath, new CutOverFile(at));
        }
    }

    private sealed record CutOverFile(DateTimeOffset At);

    private string CutOverPath => Path.Combine(directory, "cutover.json");

    private object LockFor(Guid userId) => _locks.GetOrAdd(userId, _ => new object());

    private string UserDir(Guid userId) => Path.Combine(directory, "plays", userId.ToString("N"));

    private string YearPath(Guid userId, int year) =>
        Path.Combine(UserDir(userId), year.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".json");

    private DateTimeOffset? LoadCutOver()
    {
        var file = Read<CutOverFile>(CutOverPath);
        return file?.At;
    }

    private List<PlayRecord> Load(Guid userId, int year) => Read<List<PlayRecord>>(YearPath(userId, year)) ?? [];

    private static T? Read<T>(string path)
        where T : class
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<T>(stream, Json);
        }
        catch (JsonException)
        {
            // Keep the bytes for recovery and carry on with an empty file.
            var aside = path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);
            File.Move(path, aside, overwrite: true);
            return null;
        }
    }

    private static void Save<T>(string dir, string path, T value)
    {
        EnsureDirectory(dir);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var options = new FileStreamOptions { Mode = System.IO.FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = FileMode;
        }

        try
        {
            using (var stream = new FileStream(temp, options))
            {
                JsonSerializer.Serialize(stream, value, Json);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }

    private static void EnsureDirectory(string dir)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(dir);
            return;
        }

        // Create (and tighten) each missing level, parents first.
        var missing = new Stack<string>();
        for (var d = dir; !string.IsNullOrEmpty(d) && !Directory.Exists(d); d = Path.GetDirectoryName(d))
        {
            missing.Push(d);
        }

        foreach (var d in missing)
        {
            Directory.CreateDirectory(d, DirectoryMode);
            File.SetUnixFileMode(d, DirectoryMode);
        }
    }
}
