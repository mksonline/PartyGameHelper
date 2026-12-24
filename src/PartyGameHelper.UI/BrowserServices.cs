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
    public bool IsSilent { get; private set; }

    public Task SpeakAsync(string words) => SayAsync(words, null);

    public Task SpeakAsync(string words, Reaction reaction) => SayAsync(words, reaction);

    // The answer is null when newer words cut these off, which says nothing about the voice.
    private async Task SayAsync(string words, Reaction? reaction) =>
        IsSilent = !(await js.InvokeAsync<bool?>("partyVoice.speak", words, reaction) ?? !IsSilent);

    public async Task StopAsync() => await js.InvokeVoidAsync("partyVoice.hush");
}
