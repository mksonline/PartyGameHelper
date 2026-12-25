using PartyGameHelper.Core;
using Microsoft.JSInterop;

namespace PartyGameHelper.UI;

/// <summary>Speech recognition as phone and desktop browsers offer it.</summary>
public sealed class BrowserVoiceInput(IJSRuntime js) : IVoiceInput, IDisposable
{
    private DotNetObjectReference<BrowserVoiceInput>? _self;
    private IVoiceListener? _listener;
    private Action<string>? _soFar;

    public async Task StartAsync(IVoiceListener listener)
    {
        _listener = listener;
        _self ??= DotNetObjectReference.Create(this);
        await js.InvokeVoidAsync("partyGameHelper.listen", _self);
    }

    public async Task StopAsync() => await js.InvokeVoidAsync("partyGameHelper.stopListening");

    public async Task<Dictation> DictateAsync(CancellationToken release, Action<string> soFar)
    {
        _soFar = soFar;
        _self ??= DotNetObjectReference.Create(this);
        var taking = js.InvokeAsync<Taken>("partyGameHelper.dictate", CancellationToken.None, _self);
        using var _ = release.Register(() => js.InvokeVoidAsync("partyGameHelper.finishDictating"));
        var taken = await taking;
        return new(taken.Guesses, taken.Problem is null ? null : Enum.Parse<VoiceProblem>(taken.Problem));
    }

    private sealed record Taken(string[] Guesses, string? Problem);

    [JSInvokable]
    public void SpeechStarted() => _listener?.SpeechStarted();

    [JSInvokable]
    public Task Heard(string[] guesses) => _listener?.HeardAsync(guesses) ?? Task.CompletedTask;

    [JSInvokable]
    public void DictatedSoFar(string words) => _soFar?.Invoke(words);

    [JSInvokable]
    public Task Stopped(string problem) => _listener?.StoppedAsync(Enum.Parse<VoiceProblem>(problem)) ?? Task.CompletedTask;

    public void Dispose() => _self?.Dispose();
}
