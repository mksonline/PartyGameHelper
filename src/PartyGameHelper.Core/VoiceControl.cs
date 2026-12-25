using System.Diagnostics;

namespace PartyGameHelper.Core;

public enum VoiceProblem
{
    /// <summary>This device or browser has no speech recognition.</summary>
    NotSupported,

    /// <summary>The person, or the device's settings, said no to the microphone.</summary>
    NotAllowed,

    /// <summary>Browsers only open the microphone on a secure (https) address.</summary>
    NotSecure,

    /// <summary>The speech service can't be reached, usually because there is no internet.</summary>
    NoService,
}

/// <summary>Turns speech into words. Each kind of device implements this.</summary>
public interface IVoiceInput
{
    /// <summary>
    /// Listens until <see cref="StopAsync"/>, reporting to <paramref name="listener"/>. Problems are
    /// reported there too, not thrown.
    /// </summary>
    Task StartAsync(IVoiceListener listener);

    /// <summary>Lets go of the microphone.</summary>
    Task StopAsync();

    /// <summary>
    /// Takes down everything said until <paramref name="release"/> is cancelled, across any pauses.
    /// Only the words come back. No recording is kept.
    /// </summary>
    /// <param name="soFar">Told everything understood so far, each time that changes.</param>
    Task<Dictation> DictateAsync(CancellationToken release, Action<string> soFar);
}

/// <param name="Guesses">What was said, best guess first. Empty when nothing was heard.</param>
public sealed record Dictation(IReadOnlyList<string> Guesses, VoiceProblem? Problem = null);

public interface IVoiceListener
{
    /// <summary>Someone has started to say something.</summary>
    void SpeechStarted();

    /// <summary>Something was said. Recognizers are often unsure, so they give several guesses, best first.</summary>
    Task HeardAsync(IReadOnlyList<string> guesses);

    /// <summary>Listening has stopped and won't start again by itself.</summary>
    Task StoppedAsync(VoiceProblem problem);
}

/// <param name="Words">The guess that was a command, or else the best guess.</param>
public sealed record HeardWords(string Words, CommandOutcome Outcome);

/// <summary>
/// Listens for commands while it is turned on. Lets go of the microphone while the app is speaking,
/// so that it doesn't hear itself.
/// </summary>
public sealed class VoiceControl : IVoiceListener, IDisposable
{
    private readonly GameHost _host;
    private readonly IVoiceInput _input;
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private bool _microphoneOpen;
    private bool _personSpeaking;
    private bool _answering;
    private bool _waitedForMore;
    private IReadOnlyList<string> _now = [""];
    private readonly List<IReadOnlyList<string>> _waiting = [];
    private Action? _interrupt;
    private long _answeredAt;
    private GameCommand? _command;

    /// <summary>Words that arrive this soon after a reply has begun were said before it, so they can't be the app hearing itself.</summary>
    private static readonly TimeSpan AtOnce = TimeSpan.FromSeconds(0.3);

    public VoiceControl(GameHost host, IVoiceInput input)
    {
        _host = host;
        _input = input;
        _host.Changed += FollowHost;
        _host.BetweenParts = WaitForStopAsync;
        _host.BeforeReply = WaitForMoreAsync;
    }

    /// <summary>How long a long answer waits for someone to say "stop" before it reads on.</summary>
    public TimeSpan PauseInAnswers { get; init; } = TimeSpan.FromSeconds(2.5);

    /// <summary>
    /// How long the reply to a score waits, because people pause between "Prasun 5" and "Seema 6", and the microphone is
    /// closed during the reply.
    /// </summary>
    public TimeSpan PauseBeforeReply { get; init; } = TimeSpan.FromSeconds(1.2);

    /// <summary>True when the person has asked the app to listen, even while it pauses to speak.</summary>
    public bool IsOn { get; private set; }

    /// <summary>True from the start of <see cref="DictateAsync"/> until its words are known.</summary>
    public bool IsDictating { get; private set; }

    /// <summary>What <see cref="DictateAsync"/> has understood so far. It can still change. Blank at other times.</summary>
    public string DictatedSoFar { get; private set; } = "";

    /// <summary>Why listening stopped, or null.</summary>
    public VoiceProblem? Problem { get; private set; }

    /// <summary>The last thing heard since listening was turned on.</summary>
    public HeardWords? LastHeard { get; private set; }

    /// <summary>Raised when <see cref="IsOn"/>, <see cref="IsDictating"/>, <see cref="DictatedSoFar"/> or <see cref="Problem"/> changes.</summary>
    public event Action? Changed;

    /// <summary>Raised after words were heard and any command in them has run.</summary>
    public event Action<HeardWords>? Heard;

    public async Task SetAsync(bool on)
    {
        IsOn = on;
        Problem = null;
        LastHeard = null;
        Changed?.Invoke();
        await UpdateMicrophoneAsync();
    }

    /// <summary>
    /// Takes down what is said while a button is held, whether or not listening for commands is on.
    /// The words are not treated as a command.
    /// </summary>
    /// <returns>What was said, best guess first. Empty when nothing was heard or <see cref="Problem"/> is set.</returns>
    public async Task<IReadOnlyList<string>> DictateAsync(CancellationToken release)
    {
        if (IsDictating)
            return [];

        IsDictating = true;
        Problem = null;
        Changed?.Invoke();
        try
        {
            await _host.HushAsync();
            await UpdateMicrophoneAsync();
            var dictation = await _input.DictateAsync(release, ShowSoFar);
            Problem = dictation.Problem;
            return dictation.Guesses;
        }
        catch (Exception)
        {
            Problem = VoiceProblem.NotSupported;
            return [];
        }
        finally
        {
            IsDictating = false;
            DictatedSoFar = "";
            Changed?.Invoke();
            await UpdateMicrophoneAsync();
        }
    }

    private void ShowSoFar(string words)
    {
        if (!IsDictating || words == DictatedSoFar)
            return;

        DictatedSoFar = words;
        Changed?.Invoke();
    }

    void IVoiceListener.SpeechStarted() => _personSpeaking = true;

    /// <summary>The pause lasts longer when someone is in the middle of a sentence.</summary>
    private async Task WaitForStopAsync(CancellationToken stop)
    {
        _personSpeaking = false;
        if (!IsOn)
            return;

        await Task.Delay(PauseInAnswers, stop);
        for (var i = 0; i < 20 && _personSpeaking && IsOn; i++)
            await Task.Delay(PauseInAnswers / 10, stop);
    }

    private async Task<bool> WaitForMoreAsync()
    {
        // Only once for sentences that came together, so that their replies follow each other.
        if (!IsOn || !_answering || _waitedForMore)
            return !IsDictating;

        _waitedForMore = true;
        _personSpeaking = false;
        var began = Stopwatch.GetTimestamp();
        var quietSince = began;
        var heard = _waiting.Count;
        while (IsOn && !IsDictating && Stopwatch.GetElapsedTime(began) < PauseBeforeReply * 4)
        {
            if (_waiting.Count != heard)
                (began, quietSince, heard) = (Stopwatch.GetTimestamp(), Stopwatch.GetTimestamp(), _waiting.Count);
            else if (_personSpeaking)
                quietSince = Stopwatch.GetTimestamp();
            // Someone who started a sentence gets longer, because its words only come at its end.
            if (Stopwatch.GetElapsedTime(quietSince) >= PauseBeforeReply)
                break;
            await Task.Delay(PauseBeforeReply / 20);
        }

        return !IsDictating;
    }

    async Task IVoiceListener.HeardAsync(IReadOnlyList<string> guesses)
    {
        _personSpeaking = false;

        // Words can still arrive just after the microphone was told to close.
        if (!IsOn || IsDictating || guesses.Count == 0)
            return;

        // Recognizers can also hand over several sentences at once, such as "Prasun 5" and "Seema 6". Each gets its turn, so
        // that every reply is heard. The same words again are only impatience.
        var together = _answering || (_host.IsSpeaking && Stopwatch.GetElapsedTime(_answeredAt) < AtOnce);
        if (!together)
        {
            if (_host.IsSpeaking)
                return;

            _now = [""];
            _command = null;
            _waitedForMore = false;
        }

        // The microphone opens in the pauses of a long answer, and what is said there, such as "stop", can't wait for its end.
        if (_answering && _host.IsReading && !_host.IsSpeaking)
        {
            _waiting.Clear();
            _waiting.Add(guesses);
            _interrupt?.Invoke();
        }
        else if (!_waiting.Append(_now).Any(w => PhraseMatcher.Normalize(w[0]) == PhraseMatcher.Normalize(guesses[0])) && _waiting.Count < 5)
        {
            _waiting.Add(guesses);
        }

        if (_answering)
            return;

        _answering = true;
        try
        {
            while (_waiting.Count > 0)
            {
                await UntilQuietAsync();
                if (!IsOn || IsDictating)
                    break;

                _now = _waiting[0];
                _waiting.RemoveAt(0);
                // "Next number" and "pick next" together still pick one number.
                if (_command is null || !_now.Any(g => _host.CommandIn(g) == _command))
                    _command = await AnswerAsync(_now);
            }
        }
        finally
        {
            _waiting.Clear();
            _answering = false;
            _answeredAt = Stopwatch.GetTimestamp();
        }
    }

    private async Task UntilQuietAsync()
    {
        // In a pause of a long answer, the first words don't wait either.
        if (!_host.IsSpeaking && _now[0].Length == 0)
            return;

        var quiet = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Check()
        {
            if (!(_host.IsSpeaking || _host.IsReading) || !IsOn || IsDictating)
                quiet.TrySetResult();
        }

        _host.Changed += Check;
        Changed += Check;
        _interrupt = () => quiet.TrySetResult();
        try
        {
            Check();
            await quiet.Task;
        }
        finally
        {
            _host.Changed -= Check;
            Changed -= Check;
            _interrupt = null;
        }
    }

    /// <returns>The command that ran, if it was one.</returns>
    private async Task<GameCommand?> AnswerAsync(IReadOnlyList<string> guesses)
    {
        var heard = new HeardWords(guesses[0], new(CommandResult.NotAvailable));
        foreach (var guess in guesses)
        {
            var outcome = await _host.HearAsync(guess);
            if (outcome.Result == CommandResult.NotAvailable)
                continue;

            heard = new(guess, outcome);
            break;
        }

        LastHeard = heard;
        Heard?.Invoke(heard);
        return heard.Outcome.Command;
    }

    Task IVoiceListener.StoppedAsync(VoiceProblem problem)
    {
        IsOn = false;
        Problem = problem;
        Changed?.Invoke();

        // Not awaited, because a device may report a problem while it is still being started.
        _ = UpdateMicrophoneAsync();
        return Task.CompletedTask;
    }

    private void FollowHost() => _ = UpdateMicrophoneAsync();

    private async Task UpdateMicrophoneAsync()
    {
        await _oneAtATime.WaitAsync();
        try
        {
            var open = IsOn && !IsDictating && !_host.IsSpeaking;
            if (open == _microphoneOpen)
                return;

            _microphoneOpen = open;
            await (open ? _input.StartAsync(this) : _input.StopAsync());
        }
        catch (Exception)
        {
            // Nothing was reported, so say the least specific thing. The buttons still work.
            _microphoneOpen = false;
            IsOn = false;
            Problem = VoiceProblem.NotSupported;
            Changed?.Invoke();
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    public void Dispose()
    {
        _host.Changed -= FollowHost;
        _host.BetweenParts = null;
        _host.BeforeReply = null;
        IsOn = false;
        _ = UpdateMicrophoneAsync();
    }
}
