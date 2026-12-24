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

        Assert.Equal(CommandResult.Done, (await host.RunAsync(command, confirmed: true)).Result);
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
        await host.RunAsync("reset", confirmed: true);
        await host.RunAsync("exit");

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
    public async Task Speaks_on_the_device_unless_the_tv_speaks()
    {
        var host = await NewHost();
        await host.RunAsync("start-new");
        await host.RunAsync("pick-next");
        Assert.Single(_announcer.Spoken);

        var tv = new Tv { Speaks = true };
        await host.ConnectScreenAsync(tv);
        await host.RunAsync("pick-next");
        Assert.Single(_announcer.Spoken);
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
    }

    private sealed class Tv : IGameScreen
    {
        public bool Speaks { get; init; }
        public List<ScreenUpdate> Updates { get; } = [];

        public Task<bool> ShowAsync(ScreenUpdate update)
        {
            Updates.Add(update);
            return Task.FromResult(Speaks);
        }
    }
}
