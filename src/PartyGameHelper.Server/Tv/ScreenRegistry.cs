using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Threading.Channels;
using PartyGameHelper.Core;

namespace PartyGameHelper.Server.Tv;

/// <summary>The TVs that have the TV page open, by the code each one shows. Kept in memory only.</summary>
public sealed class ScreenRegistry(TimeProvider clock)
{
    // No I, L, O, 0 or 1, which look alike across a room.
    private const string Letters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int MaxScreens = 5000;
    private static readonly TimeSpan IdleLimit = TimeSpan.FromHours(12);

    private readonly ConcurrentDictionary<string, TvLink> _screens = new();

    /// <summary>Registers a new TV, or returns null when the server is full.</summary>
    public TvLink? Create()
    {
        var now = clock.GetUtcNow();
        foreach (var (code, screen) in _screens)
        {
            if (!screen.Status.Watching && now - screen.LastUsed > IdleLimit)
                _screens.TryRemove(code, out _);
        }

        while (_screens.Count < MaxScreens)
        {
            var screen = new TvLink(RandomNumberGenerator.GetString(Letters, 5), clock);
            if (_screens.TryAdd(screen.Code, screen))
                return screen;
        }

        return null;
    }

    public TvLink? Find(string code) => _screens.GetValueOrDefault(code.ToUpperInvariant());
}

/// <summary>Passes updates from the phone to every page that shows one code.</summary>
public sealed class TvLink(string code, TimeProvider clock)
{
    private readonly TimeProvider _clock = clock;
    private readonly Lock _lock = new();
    private readonly Dictionary<Channel<ScreenUpdate>, bool> _watchers = [];
    private readonly List<Channel<string>> _phones = [];
    private ScreenUpdate? _latest;

    public string Code { get; } = code;

    public DateTimeOffset LastUsed { get; private set; } = clock.GetUtcNow();

    public ScreenStatus Status
    {
        get
        {
            lock (_lock)
                return new(_watchers.Count > 0, _watchers.ContainsValue(true));
        }
    }

    public ScreenStatus Send(ScreenUpdate update)
    {
        lock (_lock)
        {
            LastUsed = _clock.GetUtcNow();
            _latest = update with { Announcement = null, Reaction = null };
            foreach (var watcher in _watchers.Keys)
                watcher.Writer.TryWrite(update);
        }

        return Status;
    }

    /// <summary>Starts watching. The current board arrives first, so a reloaded TV catches up at once.</summary>
    public IDisposable Watch(bool speaks, out ChannelReader<ScreenUpdate> updates)
    {
        // Only the newest board matters, so a slow TV skips the ones in between.
        var channel = Channel.CreateBounded<ScreenUpdate>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });
        lock (_lock)
        {
            LastUsed = _clock.GetUtcNow();
            _watchers[channel] = speaks;
            if (_latest is not null)
                channel.Writer.TryWrite(_latest);
        }

        updates = channel.Reader;
        return new Watching(this, channel);
    }

    /// <summary>
    /// Passes a button press on the TV to the phone that connected last, so that two phones never both act on it.
    /// Returns false when no phone is listening.
    /// </summary>
    public bool Press(string commandId)
    {
        lock (_lock)
        {
            LastUsed = _clock.GetUtcNow();
            return _phones.Count > 0 && _phones[^1].Writer.TryWrite(commandId);
        }
    }

    /// <summary>Starts receiving the TV's button presses.</summary>
    public IDisposable Listen(out ChannelReader<string> presses)
    {
        // A phone that has stopped reading must not collect presses and run them all later.
        var channel = Channel.CreateBounded<string>(new BoundedChannelOptions(4) { FullMode = BoundedChannelFullMode.Wait });
        lock (_lock)
            _phones.Add(channel);

        presses = channel.Reader;
        return new Listening(this, channel);
    }

    private sealed class Listening(TvLink link, Channel<string> channel) : IDisposable
    {
        public void Dispose()
        {
            lock (link._lock)
                link._phones.Remove(channel);
        }
    }

    private sealed class Watching(TvLink link, Channel<ScreenUpdate> channel) : IDisposable
    {
        public void Dispose()
        {
            lock (link._lock)
            {
                link._watchers.Remove(channel);
                link.LastUsed = link._clock.GetUtcNow();
            }
        }
    }
}
