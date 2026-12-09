using Jellyfin.Plugin.SashimiLists.Core.Wrapped;
using Xunit;

namespace Jellyfin.Plugin.SashimiLists.Core.Tests.Wrapped;

public class PlayKeysTests
{
    private static readonly Guid User = Guid.NewGuid();
    private static readonly Guid Item = Guid.NewGuid();
    private static readonly DateTimeOffset T0 = new(2026, 3, 1, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void PlaySessionIdKeyIsUnchanged()
    {
        var tracker = PlayKeys.Tracker("ps1", "dev", Item, User);

        Assert.Equal("jf:ps1:" + User.ToString("N"), tracker);
        Assert.Equal(tracker, PlayKeys.Record("ps1", "dev", Item, User, T0));
        Assert.Equal(tracker, PlayKeys.Record("ps1", "dev", Item, User, T0.AddHours(2)));
    }

    [Fact]
    public void FallbackRecordKeysDifferForDifferentSittings()
    {
        var first = PlayKeys.Record(null, "dev", Item, User, T0);
        var second = PlayKeys.Record("", "dev", Item, User, T0.AddHours(2));

        Assert.NotEqual(first, second);
        Assert.StartsWith(PlayKeys.Tracker(null, "dev", Item, User) + ":", first);
    }

    [Fact]
    public void FallbackTrackerKeyIsSessionAndItem()
    {
        Assert.Equal(PlayKeys.Tracker(null, "dev", Item, User), PlayKeys.Tracker("", "dev", Item, User));
        Assert.NotEqual(PlayKeys.Tracker(null, "dev", Item, User), PlayKeys.Tracker(null, "dev", Guid.NewGuid(), User));
        Assert.False(string.IsNullOrEmpty(PlayKeys.Tracker(null, null, Item, User)));
    }
}
