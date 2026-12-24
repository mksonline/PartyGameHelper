using PartyGameHelper.Core;

namespace PartyGameHelper.Android;

public sealed class DeviceSessionStore : ISessionStore
{
    public Task<string?> LoadAsync(string gameId) => Task.FromResult(Preferences.Default.Get<string?>(Key(gameId), null));

    public Task SaveAsync(string gameId, string state)
    {
        Preferences.Default.Set(Key(gameId), state);
        return Task.CompletedTask;
    }

    private static string Key(string gameId) => $"session.{gameId}";
}

public sealed class DeviceAppCloser : IAppCloser
{
    public void Close() => Application.Current?.Quit();
}

/// <summary>Uses Android's own voice, because the web view inside an app has none.</summary>
public sealed class DeviceAnnouncer : IAnnouncer
{
    private CancellationTokenSource? _current;

    public async Task SpeakAsync(string words)
    {
        _current?.Cancel();
        var mine = _current = new CancellationTokenSource();
        await TextToSpeech.Default.SpeakAsync(words, cancelToken: mine.Token);
    }

    public Task StopAsync()
    {
        _current?.Cancel();
        return Task.CompletedTask;
    }
}
