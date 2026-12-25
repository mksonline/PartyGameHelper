using PartyGameHelper.Core;
using PartyGameHelper.Games.ScoreBoard;
using PartyGameHelper.Games.Tambola;

namespace PartyGameHelper.Tests;

public class VoiceControlTests
{
    private readonly Announcer _announcer = new();
    private readonly NoStore _store = new();
    private readonly Microphone _microphone = new();
    private readonly GameHost _host;
    private readonly VoiceControl _voice;

    public VoiceControlTests()
    {
        _host = new([new TambolaGame()], _store, _announcer);
        _voice = new(_host, _microphone) { PauseInAnswers = TimeSpan.FromMilliseconds(200) };
    }

    [Fact]
    public async Task The_microphone_is_closed_until_asked_and_after()
    {
        await StartAsync();
        Assert.False(_microphone.Open);
        await _voice.SetAsync(true);
        Assert.True(_microphone.Open);
        await _voice.SetAsync(false);
        Assert.False(_microphone.Open);
    }

    [Fact]
    public async Task Closes_the_microphone_while_a_number_is_spoken()
    {
        await StartAsync();
        await _voice.SetAsync(true);
        await _microphone.Say("next");

        Assert.False(_microphone.Open);
        Assert.True(_voice.IsOn);
        await _microphone.Say("next");
        Assert.Equal("1 of 90 picked", _host.Session!.Summary);

        _announcer.Finish();
        Assert.True(_microphone.Open);
    }

    [Fact]
    public async Task Tries_every_guess_but_runs_one_command()
    {
        _host.Muted = true;
        await StartAsync();
        await _voice.SetAsync(true);
        await _microphone.Say("nest", "next", "next one");

        Assert.Equal("1 of 90 picked", _host.Session!.Summary);
        Assert.Equal("next", _voice.LastHeard!.Words);
    }

    [Theory]
    [InlineData("next number next number next number")]
    [InlineData("Next number, next number please")]
    [InlineData("next next number pick next number")]
    public async Task A_command_repeated_in_one_breath_runs_once(string words)
    {
        await StartAsync();
        await _voice.SetAsync(true);
        await _microphone.Say(words);
        Assert.Equal("1 of 90 picked", _host.Session!.Summary);
    }

    [Theory]
    [InlineData("next number exit")]
    [InlineData("next number is what I said")]
    public async Task Different_things_in_one_breath_run_nothing(string words)
    {
        await StartAsync();
        await _voice.SetAsync(true);
        await _microphone.Say(words);
        Assert.False(_host.Session!.HasProgress);
        Assert.Null(_host.Asking);
    }

    [Fact]
    public async Task Commands_that_arrive_together_pick_one_number_and_it_is_spoken()
    {
        await StartAsync();
        await _voice.SetAsync(true);
        var before = _announcer.Spoken.Count;
        _store.Saving = new();
        var heard = Enumerable.Range(0, 3).Select(_ => _microphone.Say("next number")).ToArray();
        _store.Saving.SetResult();
        await Task.WhenAll(heard);

        Assert.Equal("1 of 90 picked", _host.Session!.Summary);
        Assert.Equal(before + 1, _announcer.Spoken.Count);
        _announcer.Finish();
        await _microphone.Say("next number");
        Assert.Equal("2 of 90 picked", _host.Session!.Summary);
    }

    [Fact]
    public async Task Two_wordings_of_one_command_that_arrive_together_run_once()
    {
        await StartAsync();
        await _voice.SetAsync(true);
        var heard = SayTogether("next number", "pick next");
        _announcer.Finish();
        await heard.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("1 of 90 picked", _host.Session!.Summary);
    }

    [Fact]
    public async Task Different_sentences_that_arrive_together_each_get_their_reply()
    {
        await StartAsync();
        await _voice.SetAsync(true);
        var before = _announcer.Spoken.Count;
        var heard = SayTogether("next number", "what was the last number", "next number", "exit");

        Assert.Equal(before + 1, _announcer.Spoken.Count);
        _announcer.Finish();
        await UntilSpoken(before + 2);
        Assert.Null(_host.Asking);
        _announcer.Finish();
        await UntilSpoken(before + 3);
        await heard.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(PlatformCommands.Exit, _host.Asking);
        Assert.Equal("1 of 90 picked", _host.Session!.Summary);
    }

    [Fact]
    public async Task Two_questions_that_arrive_together_are_both_answered()
    {
        await StartAsync();
        await _host.RunAsync("pick-next");
        _announcer.Finish();
        await _voice.SetAsync(true);
        var before = _announcer.Spoken.Count;
        var first = _microphone.Say("what was the last number");
        var second = _microphone.Say("how many numbers are left");
        Assert.Equal(before + 1, _announcer.Spoken.Count);
        _announcer.Finish();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
        await UntilSpoken(before + 2);
        Assert.Contains("89", _announcer.Spoken[^1]);
    }

    [Fact]
    public async Task Scores_said_with_a_pause_are_all_saved_and_the_first_shows_at_once()
    {
        var (host, voice) = await ScoresAsync();
        using var _ = voice;
        var first = _microphone.Say("Prasun 5");
        Assert.Equal("1\nPrasun|5\nSeema|", Scores(host));
        Assert.Empty(_announcer.Spoken);
        Assert.True(_microphone.Open);

        // Seema's score takes longer to say than the pause.
        await Task.Delay(100);
        _microphone.Listener!.SpeechStarted();
        await Task.Delay(400);
        Assert.Empty(_announcer.Spoken);
        await _microphone.Say("Seema 6");
        await UntilSpoken(1);
        Assert.False(_microphone.Open);
        _announcer.Finish();
        await UntilSpoken(2);
        await first.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("1\nPrasun|5\nSeema|6", Scores(host));
    }

    [Fact]
    public async Task A_button_pressed_before_the_reply_has_its_own_reply()
    {
        var (host, voice) = await ScoresAsync();
        using var _ = voice;
        var heard = _microphone.Say("Prasun 5");
        await host.RunAsync("next-round");
        await heard.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Contains("Round 2", Assert.Single(_announcer.Spoken));
        Assert.Equal("2\nPrasun|5,\nSeema|,", Scores(host));
    }

    [Fact]
    public async Task Noise_does_not_hold_up_the_reply_for_long()
    {
        var (_, voice) = await ScoresAsync();
        using var _ = voice;
        var heard = _microphone.Say("Prasun 5");
        _microphone.Listener!.SpeechStarted();
        await heard.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Single(_announcer.Spoken);
    }

    [Fact]
    public async Task Words_that_arrive_while_the_app_speaks_are_ignored()
    {
        await StartAsync();
        await _voice.SetAsync(true);
        await _microphone.Say("next number");
        await Task.Delay(400);
        await _microphone.Say("exit");
        _announcer.Finish();
        Assert.Null(_host.Asking);
    }

    [Fact]
    public async Task Turning_listening_off_drops_what_is_waiting()
    {
        await StartAsync();
        await _voice.SetAsync(true);
        var heard = SayTogether("next number", "exit");
        await _voice.SetAsync(false);
        await heard.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Null(_host.Asking);
    }

    [Fact]
    public async Task Stop_in_a_pause_does_not_wait_behind_other_words()
    {
        _host.Muted = true;
        await StartAsync();
        for (var i = 0; i < 25; i++)
            await _host.RunAsync("pick-next");
        _host.Muted = false;
        await _voice.SetAsync(true);

        var heard = SayTogether("next number", "say all numbers", "exit");
        _announcer.Finish();
        await UntilSpoken(2);
        Assert.True(_host.IsReading);
        _announcer.Finish();
        await _microphone.Say("stop");
        await heard.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(_host.IsReading);
        Assert.Equal("Okay.", _announcer.Spoken[^1]);
        Assert.Null(_host.Asking);
    }

    [Fact]
    public async Task Says_when_the_device_makes_no_sound()
    {
        await StartAsync();
        Assert.False(_host.CantSpeak);
        _announcer.IsSilent = true;
        Assert.True(_host.CantSpeak);
        await _host.SetMutedAsync(true);
        Assert.False(_host.CantSpeak);
    }

    [Theory]
    [InlineData("exit tombola")]
    [InlineData("Okay, exit Tambola please")]
    [InlineData("exit exit")]
    public async Task Understands_the_ways_people_and_recognizers_say_exit(string words)
    {
        await StartAsync();
        await _voice.SetAsync(true);
        await _microphone.Say(words);
        Assert.Equal(PlatformCommands.Exit, _host.Asking);
    }

    [Fact]
    public async Task A_spoken_reset_asks_first()
    {
        _host.Muted = true;
        await StartAsync();
        await _voice.SetAsync(true);
        await _microphone.Say("next");
        await _microphone.Say("reset");

        Assert.Equal(CommandResult.NeedsConfirmation, _voice.LastHeard!.Outcome.Result);
        Assert.True(_host.Session!.HasProgress);
    }

    [Fact]
    public async Task Chatter_is_shown_but_does_nothing()
    {
        await StartAsync();
        await _voice.SetAsync(true);
        await _microphone.Say("who is next to you");

        Assert.Equal("who is next to you", _voice.LastHeard!.Words);
        Assert.False(_host.Session!.HasProgress);
    }

    [Fact]
    public async Task A_blocked_microphone_turns_listening_off_and_can_be_tried_again()
    {
        await _voice.SetAsync(true);
        await _microphone.Listener!.StoppedAsync(VoiceProblem.NotAllowed);
        Assert.False(_voice.IsOn);
        Assert.Equal(VoiceProblem.NotAllowed, _voice.Problem);

        await _voice.SetAsync(true);
        Assert.Null(_voice.Problem);
        Assert.True(_microphone.Open);
    }

    [Fact]
    public async Task A_device_that_cannot_listen_says_so_while_starting()
    {
        _microphone.FailsWith = VoiceProblem.NotSupported;
        await _voice.SetAsync(true).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(_voice.IsOn);
        Assert.Equal(VoiceProblem.NotSupported, _voice.Problem);
    }

    [Fact]
    public async Task Listens_for_the_answer_once_the_question_is_asked()
    {
        await StartAsync();
        await _voice.SetAsync(true);
        await _microphone.Say("exit");
        Assert.False(_microphone.Open);

        _announcer.Finish();
        Assert.True(_microphone.Open);
        await _microphone.Say("yes");
        Assert.Null(_host.Session);
    }

    [Fact]
    public async Task A_long_answer_can_be_stopped_by_voice_in_its_pauses()
    {
        _host.Muted = true;
        await StartAsync();
        for (var i = 0; i < 25; i++)
            await _host.RunAsync("pick-next");
        _host.Muted = false;
        await _voice.SetAsync(true);

        await _microphone.Say("say all numbers");
        Assert.True(_host.IsReading);
        Assert.False(_microphone.Open);

        _announcer.Finish();
        Assert.True(_microphone.Open);
        // The pause is longer than it should be on a busy computer.
        for (var i = 0; i < 100 && _announcer.Spoken.Count < 2; i++)
            await Task.Delay(50);
        Assert.Equal(2, _announcer.Spoken.Count);

        _announcer.Finish();
        await _microphone.Say("stop");
        Assert.False(_host.IsReading);
        await Task.Delay(400);
        Assert.Equal("Okay.", _announcer.Spoken[^1]);
        Assert.Equal(3, _announcer.Spoken.Count);
    }

    [Fact]
    public async Task A_new_command_ends_a_long_answer()
    {
        _host.Muted = true;
        await StartAsync();
        for (var i = 0; i < 25; i++)
            await _host.RunAsync("pick-next");
        _host.Muted = false;

        await _host.HearAsync("say all numbers");
        await _host.RunAsync("pick-next");
        _announcer.Finish();
        Assert.False(_host.IsReading);
        Assert.StartsWith("Ok! The next number is", _announcer.Spoken[^1]);
        Assert.Equal(2, _announcer.Spoken.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Holding_a_button_takes_down_words_without_running_them(bool listening)
    {
        await StartAsync();
        await _voice.SetAsync(listening);
        using var held = new CancellationTokenSource();
        var taking = _voice.DictateAsync(held.Token);

        Assert.True(_voice.IsDictating);
        Assert.False(_microphone.Open);
        if (listening)
            await _microphone.Say("next");

        _microphone.Dictated = new(["next"]);
        held.Cancel();
        Assert.Equal(["next"], await taking);
        Assert.False(_voice.IsDictating);
        Assert.Equal(listening, _microphone.Open);
        Assert.False(_host.Session!.HasProgress);
    }

    [Fact]
    public async Task Holding_a_button_shows_the_words_as_they_are_heard()
    {
        using var held = new CancellationTokenSource();
        var shown = new List<string>();
        _voice.Changed += () => shown.Add(_voice.DictatedSoFar);
        var taking = _voice.DictateAsync(held.Token);
        _microphone.SoFar!("Seema");
        _microphone.SoFar("Seema");
        _microphone.SoFar("Seema first row");
        held.Cancel();
        await taking;
        _microphone.SoFar("too late");

        Assert.Equal(["", "Seema", "Seema first row", ""], shown);
        Assert.Equal("", _voice.DictatedSoFar);
    }

    [Fact]
    public async Task Holding_a_button_reports_a_blocked_microphone()
    {
        _microphone.Dictated = new([], VoiceProblem.NotAllowed);
        Assert.Empty(await _voice.DictateAsync(new(canceled: true)));
        Assert.Equal(VoiceProblem.NotAllowed, _voice.Problem);
    }

    [Fact]
    public async Task Holding_a_button_cuts_the_app_short()
    {
        await StartAsync();
        await _host.RunAsync("pick-next");
        Assert.True(_host.IsSpeaking);
        await _voice.DictateAsync(new(canceled: true));
        Assert.False(_host.IsSpeaking);
    }

    /// <summary>Saving takes a moment, so the later sentences arrive while the first is being handled.</summary>
    private Task SayTogether(params string[] sentences)
    {
        var saving = _store.Saving = new();
        var heard = sentences.Select(s => _microphone.Say(s)).ToArray();
        _store.Saving = null;
        saving.SetResult();
        return Task.WhenAll(heard);
    }

    private async Task UntilSpoken(int count)
    {
        for (var i = 0; i < 100 && _announcer.Spoken.Count < count; i++)
            await Task.Delay(20);
        Assert.Equal(count, _announcer.Spoken.Count);
    }

    private async Task<(GameHost Host, VoiceControl Voice)> ScoresAsync()
    {
        var host = new GameHost([new ScoreBoardGame()], _store, _announcer) { Muted = true };
        var voice = new VoiceControl(host, _microphone) { PauseBeforeReply = TimeSpan.FromMilliseconds(250) };
        await host.RunAsync("start-new");
        await host.HearAsync("add Prasun and Seema");
        host.Muted = false;
        await voice.SetAsync(true);
        return (host, voice);
    }

    /// <summary>Without the characters, which are given out by chance.</summary>
    private static string Scores(GameHost host)
    {
        var board = (ScoreBoardSession)host.Session!;
        return $"{board.Rounds}\n{string.Join('\n', board.Players.Select(p => $"{p.Name}|{string.Join(',', p.Scores)}"))}";
    }

    private async Task StartAsync()
    {
        await _host.RunAsync("start-new");
        if (!_host.Muted)
            _announcer.Finish();
    }

    private sealed class Microphone : IVoiceInput
    {
        public bool Open { get; private set; }
        public IVoiceListener? Listener { get; private set; }

        public VoiceProblem? FailsWith { get; set; }

        public async Task StartAsync(IVoiceListener listener)
        {
            Listener = listener;
            Open = true;
            if (FailsWith is { } problem)
                await listener.StoppedAsync(problem);
        }

        public Task StopAsync()
        {
            Open = false;
            return Task.CompletedTask;
        }

        public Action<string>? SoFar { get; private set; }

        public Dictation Dictated { get; set; } = new([]);

        public async Task<Dictation> DictateAsync(CancellationToken release, Action<string> soFar)
        {
            SoFar = soFar;
            var released = new TaskCompletionSource();
            using var _ = release.Register(released.SetResult);
            await released.Task;
            return Dictated;
        }

        public Task Say(params string[] guesses) => Listener!.HeardAsync(guesses);
    }

    private sealed class Announcer : IAnnouncer
    {
        private TaskCompletionSource _speaking = new();

        public List<string> Spoken { get; } = [];

        public bool IsSilent { get; set; }

        public Task SpeakAsync(string words)
        {
            // Newer words cut off older ones, as on a real device.
            _speaking.TrySetResult();
            Spoken.Add(words);
            return (_speaking = new()).Task;
        }

        public Task StopAsync()
        {
            _speaking.TrySetResult();
            return Task.CompletedTask;
        }

        public void Finish() => _speaking.SetResult();
    }

    private sealed class NoStore : ISessionStore
    {
        public Task<string?> LoadAsync(string gameId) => Task.FromResult<string?>(null);
        /// <summary>Set to make saving take a while, as it does in a browser.</summary>
        public TaskCompletionSource? Saving { get; set; }

        public Task SaveAsync(string gameId, string state) => Saving?.Task ?? Task.CompletedTask;
    }
}
