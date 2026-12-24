using PartyGameHelper.Core;
using PartyGameHelper.Games.Tambola;

namespace PartyGameHelper.Tests;

public class VoiceControlTests
{
    private readonly Announcer _announcer = new();
    private readonly Microphone _microphone = new();
    private readonly GameHost _host;
    private readonly VoiceControl _voice;

    public VoiceControlTests()
    {
        _host = new([new TambolaGame()], new NoStore(), _announcer);
        _voice = new(_host, _microphone);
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

        public Task Say(params string[] guesses) => Listener!.HeardAsync(guesses);
    }

    private sealed class Announcer : IAnnouncer
    {
        private TaskCompletionSource _speaking = new();

        public Task SpeakAsync(string words) => (_speaking = new()).Task;

        public void Finish() => _speaking.SetResult();
    }

    private sealed class NoStore : ISessionStore
    {
        public Task<string?> LoadAsync(string gameId) => Task.FromResult<string?>(null);
        public Task SaveAsync(string gameId, string state) => Task.CompletedTask;
    }
}
