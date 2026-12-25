using Android.Content;
using Android.Runtime;
using Android.Speech;
using PartyGameHelper.Core;
using Microsoft.Maui.ApplicationModel;
using Bundle = Android.OS.Bundle;

namespace PartyGameHelper.Android;

/// <summary>
/// Android's own speech recognition, because the web view inside an app has none. It hears one sentence
/// at a time, so it is started again after each one.
/// </summary>
public sealed class DeviceVoiceInput : Java.Lang.Object, IVoiceInput, IRecognitionListener
{
    private const int FailuresAllowed = 3;

    private SpeechRecognizer? _recognizer;
    private IVoiceListener? _listener;
    private string? _language = "en-IN";
    private int _failures;

    // Each start and stop moves this on, so that a delayed restart from before it does nothing.
    private int _turn;

    public DeviceVoiceInput() => Platform.ActivityStateChanged += (_, e) =>
    {
        // Android closes the microphone to apps that aren't on screen.
        if (_listener is null)
            return;
        if (e.State == ActivityState.Paused)
            Close();
        else if (e.State == ActivityState.Resumed)
            Listen();
    };

    public Task StartAsync(IVoiceListener listener) => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        if (await FindProblemAsync() is { } reason)
        {
            _ = listener.StoppedAsync(reason);
            return;
        }

        _listener = listener;
        _failures = 0;
        Listen();
    });

    public Task StopAsync() => MainThread.InvokeOnMainThreadAsync(() =>
    {
        _listener = null;
        Close();
    });

    public Task<Dictation> DictateAsync(CancellationToken release, Action<string> soFar) => MainThread.InvokeOnMainThreadAsync(async () =>
        await FindProblemAsync() is { } reason ? new Dictation([], reason) : await new DeviceDictation(soFar).TakeAsync(release));

    private static async Task<VoiceProblem?> FindProblemAsync() =>
        !SpeechRecognizer.IsRecognitionAvailable(Platform.AppContext) ? VoiceProblem.NotSupported
        : await Permissions.RequestAsync<Permissions.Microphone>() != PermissionStatus.Granted ? VoiceProblem.NotAllowed
        : null;

    /// <summary>Asks for one sentence, in the given language or the phone's own.</summary>
    internal static Intent Request(string? language)
    {
        var intent = new Intent(RecognizerIntent.ActionRecognizeSpeech);
        intent.PutExtra(RecognizerIntent.ExtraLanguageModel, RecognizerIntent.LanguageModelFreeForm);
        intent.PutExtra(RecognizerIntent.ExtraMaxResults, 5);
        if (language is not null)
            intent.PutExtra(RecognizerIntent.ExtraLanguage, language);
        return intent;
    }

    private void Listen()
    {
        Close();
        _recognizer = SpeechRecognizer.CreateSpeechRecognizer(Platform.AppContext);
        if (_recognizer is null)
        {
            Stop(VoiceProblem.NotSupported);
            return;
        }

        _recognizer.SetRecognitionListener(this);
        _recognizer.StartListening(Request(_language));
    }

    private void Close()
    {
        _turn++;
        _recognizer?.Destroy();
        _recognizer = null;
    }

    private async Task ListenAgainAsync()
    {
        var turn = _turn;
        await Task.Delay(TimeSpan.FromMilliseconds(150 * Math.Pow(2, Math.Min(_failures, 5))));
        if (turn == _turn && _listener is not null)
            Listen();
    }

    private void Stop(VoiceProblem problem)
    {
        var listener = _listener;
        _listener = null;
        Close();
        _ = listener?.StoppedAsync(problem);
    }

    void IRecognitionListener.OnResults(Bundle? results)
    {
        _failures = 0;
        if (results?.GetStringArrayList(SpeechRecognizer.ResultsRecognition) is { Count: > 0 } guesses)
            _ = _listener?.HeardAsync([.. guesses]);
        _ = ListenAgainAsync();
    }

    void IRecognitionListener.OnError([GeneratedEnum] SpeechRecognizerError error)
    {
        switch (error)
        {
            case SpeechRecognizerError.InsufficientPermissions:
                Stop(VoiceProblem.NotAllowed);
                return;

            // Indian English isn't on every phone, so fall back to the phone's own language.
#pragma warning disable CA1416 // Older versions of Android never send these.
            case SpeechRecognizerError.LanguageNotSupported or SpeechRecognizerError.LanguageUnavailable:
#pragma warning restore CA1416
                if (_language is null)
                {
                    Stop(VoiceProblem.NotSupported);
                    return;
                }
                _language = null;
                break;

            // Silence, or something that wasn't speech.
            case SpeechRecognizerError.NoMatch or SpeechRecognizerError.SpeechTimeout:
                _failures = 0;
                break;

            default:
                if (++_failures > FailuresAllowed)
                {
                    Stop(VoiceProblem.NoService);
                    return;
                }
                break;
        }

        _ = ListenAgainAsync();
    }

    void IRecognitionListener.OnBeginningOfSpeech() => _listener?.SpeechStarted();
    void IRecognitionListener.OnBufferReceived(byte[]? buffer) { }
    void IRecognitionListener.OnEndOfSpeech() { }
    void IRecognitionListener.OnEvent(int eventType, Bundle? @params) { }
    void IRecognitionListener.OnPartialResults(Bundle? partialResults) { }
    void IRecognitionListener.OnReadyForSpeech(Bundle? @params) { }
    void IRecognitionListener.OnRmsChanged(float rmsdB) { }
}
