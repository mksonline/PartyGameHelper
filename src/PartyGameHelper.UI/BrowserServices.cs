using PartyGameHelper.Core;
using Microsoft.JSInterop;

namespace PartyGameHelper.UI;

public sealed class BrowserSessionStore(IJSRuntime js) : ISessionStore
{
    public async Task<string?> LoadAsync(string gameId) =>
        await js.InvokeAsync<string?>("partyGameHelper.load", Key(gameId));

    public async Task SaveAsync(string gameId, string state) =>
        await js.InvokeVoidAsync("partyGameHelper.save", Key(gameId), state);

    private static string Key(string gameId) => $"session.{gameId}";
}

public sealed class BrowserAnnouncer(IJSRuntime js) : IAnnouncer
{
    public async Task SpeakAsync(string words) => await js.InvokeVoidAsync("partyVoice.speak", words, null);

    public async Task SpeakAsync(string words, Reaction reaction) => await js.InvokeVoidAsync("partyVoice.speak", words, reaction);

    public async Task StopAsync() => await js.InvokeVoidAsync("partyVoice.hush");
}
