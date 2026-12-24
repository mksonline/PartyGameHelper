using Microsoft.JSInterop;
using PartyGameHelper.Core;

namespace PartyGameHelper.UI;

/// <summary>
/// Plays the cartoon sounds in the page, for an app that speaks with the device's own voice. Register one only there.
/// The page hands itself over when it opens, because services that live as long as the app can't reach it.
/// </summary>
public sealed class PageSounds
{
    public IJSRuntime? Page { get; set; }

    /// <summary>Completes when the sound has ended or was cut short.</summary>
    public async Task PlayAsync(Reaction reaction)
    {
        if (Page is not null)
            await Page.InvokeVoidAsync("partyVoice.sound", reaction);
    }

    public async Task StopAsync()
    {
        if (Page is not null)
            await Page.InvokeVoidAsync("partyVoice.hush");
    }
}
