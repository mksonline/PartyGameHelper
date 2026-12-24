using PartyGameHelper.Core;
using Microsoft.JSInterop;

namespace PartyGameHelper.UI;

/// <summary>Speech recognition as phone and desktop browsers offer it.</summary>
public sealed class BrowserVoiceInput(IJSRuntime js) : IVoiceInput, IDisposable
{
    private DotNetObjectReference<BrowserVoiceInput>? _self;
    private IVoiceListener? _listener;

    public async Task StartAsync(IVoiceListener listener)
    {
        _listener = listener;
        _self ??= DotNetObjectReference.Create(this);
        await js.InvokeVoidAsync("partyGameHelper.listen", _self);
    }

    public async Task StopAsync() => await js.InvokeVoidAsync("partyGameHelper.stopListening");

    [JSInvokable]
    public void SpeechStarted() => _listener?.SpeechStarted();

    [JSInvokable]
    public Task Heard(string[] guesses) => _listener?.HeardAsync(guesses) ?? Task.CompletedTask;

    [JSInvokable]
    public Task Stopped(string problem) => _listener?.StoppedAsync(Enum.Parse<VoiceProblem>(problem)) ?? Task.CompletedTask;

    public void Dispose() => _self?.Dispose();
}
