using Android.Runtime;
using Android.Speech;
using PartyGameHelper.Core;
using Microsoft.Maui.ApplicationModel;
using Bundle = Android.OS.Bundle;

namespace PartyGameHelper.Android;

/// <summary>
/// Takes down what is said while a button is held. Android ends a sentence at a pause, so this starts
/// again until the button is let go. Use each one once, on the main thread.
/// </summary>
internal sealed class DeviceDictation(Action<string> soFar) : Java.Lang.Object, IRecognitionListener
{
    private const int FailuresAllowed = 3;
    private static readonly TimeSpan LongestWaitForWords = TimeSpan.FromSeconds(3);

    private readonly TaskCompletionSource<Dictation> _done = new();
    private readonly List<IReadOnlyList<string>> _said = [];
    private SpeechRecognizer? _recognizer;
    private string? _language = "en-IN";
    private string? _unsure;
    private bool _released;
    private int _failures;

    public async Task<Dictation> TakeAsync(CancellationToken release)
    {
        Listen();
        using var _ = release.Register(() => MainThread.BeginInvokeOnMainThread(Release));
        return await _done.Task;
    }

    private void Listen()
    {
        _recognizer?.Destroy();
        _recognizer = SpeechRecognizer.CreateSpeechRecognizer(Platform.AppContext);
        if (_recognizer is null)
        {
            Finish(VoiceProblem.NotSupported);
            return;
        }

        var request = DeviceVoiceInput.Request(_language);
        request.PutExtra(RecognizerIntent.ExtraPartialResults, true);
        _recognizer.SetRecognitionListener(this);
        _recognizer.StartListening(request);
    }

    private async void Release()
    {
        _released = true;
        if (_recognizer is null)
        {
            Finish();
            return;
        }

        // The last words arrive in OnResults or, if there were none, OnError.
        _recognizer.StopListening();
        await Task.Delay(LongestWaitForWords);
        Finish();
    }

    /// <summary>Ends here if the button was let go, and otherwise carries on listening.</summary>
    private async Task CarryOnAsync()
    {
        Keep();
        _recognizer?.Destroy();
        _recognizer = null;
        if (!_released)
            await Task.Delay(150);
        if (_released)
            Finish();
        else if (!_done.Task.IsCompleted)
            Listen();
    }

    private void Keep()
    {
        if (_unsure is not null)
            _said.Add([_unsure]);
        _unsure = null;
    }

    private void Finish(VoiceProblem? problem = null)
    {
        if (_done.Task.IsCompleted)
            return;

        Keep();
        _recognizer?.Destroy();
        _recognizer = null;
        // The other guesses only help when everything was said in one go.
        _done.TrySetResult(new(_said.Count == 1 ? _said[0] : _said.Count == 0 ? [] : [string.Join(' ', _said.Select(part => part[0]))], problem));
    }

    private void TellSoFar() => soFar(string.Join(' ', _said.Select(part => part[0]).Append(_unsure).OfType<string>()));

    private static IList<string>? Words(Bundle? results) => results?.GetStringArrayList(SpeechRecognizer.ResultsRecognition);

    void IRecognitionListener.OnPartialResults(Bundle? partialResults)
    {
        if (Words(partialResults) is { Count: > 0 } words && words[0].Length > 0)
        {
            _unsure = words[0];
            TellSoFar();
        }
    }

    void IRecognitionListener.OnResults(Bundle? results)
    {
        _failures = 0;
        if (Words(results) is { Count: > 0 } words && words[0].Length > 0)
        {
            _unsure = null;
            _said.Add([.. words]);
            TellSoFar();
        }

        _ = CarryOnAsync();
    }

    void IRecognitionListener.OnError([GeneratedEnum] SpeechRecognizerError error)
    {
        switch (error)
        {
            case SpeechRecognizerError.InsufficientPermissions:
                Finish(VoiceProblem.NotAllowed);
                return;

            // Indian English isn't on every phone, so fall back to the phone's own language.
#pragma warning disable CA1416 // Older versions of Android never send these.
            case SpeechRecognizerError.LanguageNotSupported or SpeechRecognizerError.LanguageUnavailable:
#pragma warning restore CA1416
                if (_language is null)
                {
                    Finish(VoiceProblem.NotSupported);
                    return;
                }
                _language = null;
                break;

            // Silence, or something that wasn't speech.
            case SpeechRecognizerError.NoMatch or SpeechRecognizerError.SpeechTimeout:
                break;

            default:
                if (++_failures > FailuresAllowed)
                {
                    Finish(VoiceProblem.NoService);
                    return;
                }
                break;
        }

        _ = CarryOnAsync();
    }

    void IRecognitionListener.OnBeginningOfSpeech() { }
    void IRecognitionListener.OnBufferReceived(byte[]? buffer) { }
    void IRecognitionListener.OnEndOfSpeech() { }
    void IRecognitionListener.OnEvent(int eventType, Bundle? @params) { }
    void IRecognitionListener.OnReadyForSpeech(Bundle? @params) { }
    void IRecognitionListener.OnRmsChanged(float rmsdB) { }
}
