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

    public Task SpeakAsync(string words) => SpeakAsync(words, pitch: 1);

    public Task SpeakPlayfullyAsync(string words) => SpeakAsync(words, pitch: 1.5f);

    private async Task SpeakAsync(string words, float pitch)
    {
        _current?.Cancel();
        var mine = _current = new CancellationTokenSource();
        await TextToSpeech.Default.SpeakAsync(words, new SpeechOptions { Pitch = pitch }, mine.Token);
    }

    public Task StopAsync()
    {
        _current?.Cancel();
        return Task.CompletedTask;
    }
}
