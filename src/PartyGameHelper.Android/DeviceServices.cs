using PartyGameHelper.Core;
using PartyGameHelper.UI;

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
public sealed class DeviceAnnouncer(PageSounds sounds) : IAnnouncer
{
    private CancellationTokenSource? _current;

    public Task SpeakAsync(string words) => SayAsync(words, null);

    public Task SpeakAsync(string words, Reaction reaction) => SayAsync(words, reaction);

    private async Task SayAsync(string words, Reaction? reaction)
    {
        await StopAsync();
        var mine = _current = new CancellationTokenSource();
        if (reaction is not null)
        {
            try
            {
                await sounds.PlayAsync(reaction);
            }
            catch (Exception)
            {
                // The words matter more than the sound.
            }

            mine.Token.ThrowIfCancellationRequested();
            if (reaction.Words.Length > 0)
                await TextToSpeech.Default.SpeakAsync(reaction.Words, new SpeechOptions { Pitch = (float)reaction.Pitch }, mine.Token);
            mine.Token.ThrowIfCancellationRequested();
        }

        await TextToSpeech.Default.SpeakAsync(words, new SpeechOptions { Pitch = 1 }, mine.Token);
    }

    public async Task StopAsync()
    {
        _current?.Cancel();
        try
        {
            await sounds.StopAsync();
        }
        catch (Exception)
        {
            // The page isn't open yet, so it isn't making a sound either.
        }
    }
}
