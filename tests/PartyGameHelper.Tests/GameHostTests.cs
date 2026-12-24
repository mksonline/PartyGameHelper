using PartyGameHelper.Core;
using PartyGameHelper.Games.Tambola;

namespace PartyGameHelper.Tests;

public class GameHostTests
{
    private readonly MemoryStore _store = new();
    private readonly Announcer _announcer = new();

    [Fact]
    public async Task A_closed_app_can_open_the_last_session()
    {
        var first = await NewHost();
        await first.RunAsync("start-new");
        await first.RunAsync("pick-next");
        await first.RunAsync("pick-next");
        var before = first.Session!.Save();

        var second = await NewHost();
        Assert.Null(second.Session);
        await second.RunAsync("open-last");

        Assert.Equal(before, second.Session!.Save());
    }

    [Fact]
    public async Task Exit_goes_home_and_keeps_the_session()
    {
        var host = await NewHost();
        await host.RunAsync("start-new");
        await host.RunAsync("pick-next");
        await host.RunAsync("exit");
        await host.RunAsync("yes");

        Assert.Null(host.Session);
        Assert.Contains(PlatformCommands.OpenLast, host.Commands);
    }

    [Theory]
    [InlineData("reset")]
    [InlineData("start-new")]
    public async Task A_game_in_progress_is_not_thrown_away_without_asking(string command)
    {
        var host = await NewHost();
        await host.RunAsync("start-new");
        await host.RunAsync("pick-next");
        var before = host.Session!.Save();

        Assert.Equal(CommandResult.NeedsConfirmation, (await host.RunAsync(command)).Result);
        Assert.Equal(before, host.Session!.Save());

        Assert.Equal(CommandResult.Done, (await host.RunAsync("yes")).Result);
        Assert.False(host.Session!.HasProgress);
    }

    [Fact]
    public async Task Starting_new_from_home_asks_when_there_is_a_saved_game()
    {
        _store.Saved["tambola"] = "4,8,15";
        var host = await NewHost();

        Assert.Equal(CommandResult.NeedsConfirmation, (await host.RunAsync("start-new")).Result);
        Assert.Null(host.Session);
    }

    [Fact]
    public async Task A_reset_board_is_not_offered_as_the_last_session()
    {
        var host = await NewHost();
        await host.RunAsync("start-new");
        await host.RunAsync("pick-next");
        await host.RunAsync("reset");
        await host.RunAsync("yes");
        await host.RunAsync("exit");
        await host.RunAsync("yes");

        Assert.DoesNotContain(PlatformCommands.OpenLast, host.Commands);
        Assert.DoesNotContain(PlatformCommands.OpenLast, (await NewHost()).Commands);
    }

    [Fact]
    public async Task A_damaged_save_is_ignored()
    {
        _store.Saved["tambola"] = "4,4";
        Assert.DoesNotContain(PlatformCommands.OpenLast, (await NewHost()).Commands);
    }

    [Fact]
    public async Task Play_goes_on_when_saving_fails()
    {
        var host = await NewHost();
        _store.Broken = true;
        await host.RunAsync("start-new");
        await host.RunAsync("pick-next");

        Assert.True(host.Session!.HasProgress);
        Assert.True(host.SaveFailed);
    }

    [Theory]
    [InlineData("Pick next number")]
    [InlineData("Next")]
    [InlineData("Next Please!")]
    [InlineData("Pick the next one")]
    [InlineData("Give me the next number")]
    [InlineData("Another number, please")]
    public async Task Spoken_words_pick_a_number(string words)
    {
        var host = await NewHost();
        await host.RunAsync("start-new");
        await host.HearAsync(words);
        Assert.Equal("1 of 90 picked", host.Session!.Summary);
    }

    [Fact]
    public async Task Spoken_words_open_start_and_exit()
    {
        _store.Saved["tambola"] = "4,8,15";
        var host = await NewHost();

        await host.HearAsync("Open Last Session");
        Assert.Equal("4,8,15", host.Session!.Save());
        await host.HearAsync("Exit Tambola");
        Assert.NotNull(host.Session);
        await host.HearAsync("Yes");
        Assert.Null(host.Session);
        Assert.Equal(CommandResult.NeedsConfirmation, (await host.HearAsync("Start new session")).Result);
    }

    [Theory]
    [InlineData("who is sitting next to you")]
    [InlineData("I will exit in a minute")]
    [InlineData("")]
    [InlineData("please")]
    public async Task Chatter_does_nothing(string words)
    {
        var host = await NewHost();
        await host.RunAsync("start-new");
        Assert.Equal(CommandResult.NotAvailable, (await host.HearAsync(words)).Result);
        Assert.False(host.Session!.HasProgress);
    }

    [Fact]
    public async Task Says_every_action_out_loud()
    {
        _store.Saved["tambola"] = "4,8,15";
        var host = await NewHost();
        foreach (var words in new[] { "open last session", "next", "reset", "no", "reset", "yes", "exit", "yes", "start new session" })
            await host.HearAsync(words);

        var number = _announcer.Spoken[1];
        Assert.Matches(@"^The next number is\.\.\. number \d+\.$", number);
        Assert.Equal(
        [
            "Opening the last session. 3 of 90 picked.",
            number,
            "Do you want to reset this game?",
            "Okay, carrying on.",
            "Do you want to reset this game?",
            "The game is reset.",
            "Do you want to exit this game?",
            "Exiting Tambola.",
            "Starting a new session of Tambola.",
        ], _announcer.Spoken);
    }

    [Fact]
    public async Task Yes_only_answers_a_question_that_is_still_open()
    {
        var host = await NewHost();
        await host.RunAsync("start-new");
        await host.RunAsync("pick-next");
        Assert.Equal(CommandResult.NotAvailable, (await host.HearAsync("yes")).Result);

        await host.RunAsync("reset");
        await host.HearAsync("next");
        Assert.Null(host.Asking);
        Assert.Equal(CommandResult.NotAvailable, (await host.HearAsync("yes")).Result);
        Assert.Equal("2 of 90 picked", host.Session!.Summary);

        await host.RunAsync("exit");
        await host.HearAsync("No, thank you");
        Assert.NotNull(host.Session);
        Assert.Null(host.Asking);
    }

    [Fact]
    public async Task Speaks_on_the_device_unless_the_tv_speaks()
    {
        var host = await NewHost();
        await host.RunAsync("start-new");
        await host.RunAsync("pick-next");
        Assert.Equal(2, _announcer.Spoken.Count);

        var tv = new Tv { Speaks = true };
        await host.ConnectScreenAsync(tv);
        await host.RunAsync("pick-next");
        Assert.Equal(2, _announcer.Spoken.Count);
        Assert.True(host.IsSpeaking);
        Assert.Equal(host.Session!.Save(), tv.Updates[^1].State);
        Assert.NotNull(tv.Updates[^1].Announcement);
    }

    [Fact]
    public async Task Muted_means_silent_everywhere()
    {
        var host = await NewHost();
        var tv = new Tv();
        await host.ConnectScreenAsync(tv);
        host.Muted = true;
        await host.RunAsync("start-new");
        await host.RunAsync("pick-next");

        Assert.Empty(_announcer.Spoken);
        Assert.All(tv.Updates, u => Assert.Null(u.Announcement));
    }

    [Fact]
    public async Task Turning_the_sound_off_stops_the_words_being_spoken_here_and_on_the_tv()
    {
        var host = await NewHost();
        var tv = new Tv { Speaks = true };
        await host.ConnectScreenAsync(tv);
        await host.RunAsync("start-new");
        Assert.True(host.IsSpeaking);

        await host.SetMutedAsync(true);
        // The words end on another thread, long before their time is up.
        for (var i = 0; i < 40 && host.IsSpeaking; i++)
            await Task.Delay(20);
        Assert.False(host.IsSpeaking);
        Assert.True(_announcer.Stopped);
        // Empty words cut off the words that the TV is speaking.
        Assert.Equal("", tv.Updates[^1].Announcement);
    }

    [Fact]
    public async Task Back_goes_one_step_back_until_the_page_with_all_games()
    {
        var host = await NewHost();
        Assert.False(await host.BackAsync());

        await host.RunAsync("choose-tambola");
        await host.RunAsync("start-new");
        Assert.True(await host.BackAsync());
        Assert.Equal(PlatformCommands.Exit, host.Asking);
        Assert.True(await host.BackAsync());
        Assert.Null(host.Asking);
        Assert.NotNull(host.Session);

        await host.RunAsync("exit");
        await host.RunAsync("yes");
        await host.RunAsync("choose-tambola");
        Assert.True(await host.BackAsync());
        Assert.False(host.IsChosen);
        Assert.False(await host.BackAsync());
    }

    [Fact]
    public async Task Winners_are_spoken_saved_and_read_back()
    {
        var host = await NewHost();
        Assert.Null(await host.RecordWinAsync(["Seema completed first row"]));
        await host.RunAsync("start-new");
        await host.RecordWinAsync(["Seema completed first row"]);
        Assert.Equal("Saved. Seema completed first row.", _announcer.Spoken[^1]);

        var later = await NewHost();
        await later.RunAsync("open-last");
        Assert.Equal(CommandResult.Answered, (await later.HearAsync("who won what")).Result);
        Assert.Equal("Seema completed first row.", _announcer.Spoken[^1]);
    }

    [Fact]
    public async Task Buttons_on_the_tv_run_commands_until_it_is_disconnected()
    {
        var host = await NewHost();
        var tv = new Tv();
        await host.ConnectScreenAsync(tv);

        await tv.Press!("start-new");
        await tv.Press("pick-next");
        await tv.Press("reset");
        Assert.Equal("Do you want to reset this game?", tv.Updates[^1].Question);
        Assert.Contains("yes", tv.Updates[^1].Commands!);

        await tv.Press("yes");
        Assert.Null(tv.Updates[^1].Question);
        Assert.False(host.Session!.HasProgress);
        Assert.DoesNotContain("reset", tv.Updates[^1].Commands!);

        await host.ConnectScreenAsync(null);
        Assert.True(tv.Stopped.IsCancellationRequested);
    }

    private async Task<GameHost> NewHost()
    {
        var host = new GameHost([new TambolaGame()], _store, _announcer);
        await host.InitializeAsync();
        return host;
    }

    private sealed class MemoryStore : ISessionStore
    {
        public Dictionary<string, string> Saved { get; } = [];
        public bool Broken { get; set; }

        public Task<string?> LoadAsync(string gameId) => Task.FromResult(Saved.GetValueOrDefault(gameId));

        public Task SaveAsync(string gameId, string state)
        {
            if (Broken)
                throw new InvalidOperationException("full");
            Saved[gameId] = state;
            return Task.CompletedTask;
        }
    }

    private sealed class Announcer : IAnnouncer
    {
        public List<string> Spoken { get; } = [];

        public Task SpeakAsync(string words)
        {
            Spoken.Add(words);
            return Task.CompletedTask;
        }

        public bool Stopped { get; private set; }

        public Task StopAsync()
        {
            Stopped = true;
            return Task.CompletedTask;
        }
    }

    private sealed class Tv : IGameScreen
    {
        public bool Speaks { get; init; }
        public List<ScreenUpdate> Updates { get; } = [];
        public Func<string, Task>? Press { get; private set; }
        public CancellationToken Stopped { get; private set; }

        public Task ListenAsync(Func<string, Task> onCommand, CancellationToken stop)
        {
            (Press, Stopped) = (onCommand, stop);
            return Task.CompletedTask;
        }

        public Task<bool> ShowAsync(ScreenUpdate update)
        {
            Updates.Add(update);
            return Task.FromResult(Speaks);
        }
    }
}
