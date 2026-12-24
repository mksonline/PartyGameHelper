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

/// <summary>
/// The game server on a computer in the same home. The person types its address once. When a server is hosted
/// online, this is the place for its address.
/// </summary>
public sealed class HomeGameServer() : GameServer(Remembered())
{
    private const string Key = "game-server";

    public override bool CanBeChosen => true;

    public override void Choose(Uri address)
    {
        Http = HomeNetwork.Connect(address);
        Preferences.Default.Set(Key, address.ToString());
    }

    private static HttpClient? Remembered() =>
        HomeNetwork.Read(Preferences.Default.Get(Key, "")) is { } address ? HomeNetwork.Connect(address) : null;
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
