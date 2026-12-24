using PartyGameHelper.Core;
using PartyGameHelper.Games.ScoreBoard;
using PartyGameHelper.Games.Tambola;

namespace PartyGameHelper.Tests;

public class ScoreBoardTests
{
    [Fact]
    public void Rounds_number_themselves_and_only_the_last_can_go()
    {
        var board = Board("3\nPrasun|5,,7\nSeema|1,2,3");
        board.Run("next-round");
        Assert.Equal(4, board.Rounds);
        Assert.StartsWith("Only the last", board.Hear("remove round 2"));
        Assert.Equal(4, board.Rounds);
        board.Hear("remove last round");
        board.Hear("delete round 3");
        Assert.Equal("2\nPrasun|5,\nSeema|1,2", board.Save());
        board.RemoveLastRound();
        Assert.Null(board.RemoveLastRound());
        Assert.Equal(1, board.Rounds);
    }

    [Theory]
    [InlineData("Add Player Manish", "Manish")]
    [InlineData("add player, prasun.", "Prasun")]
    [InlineData("Please add player Asha O'Brien please", "Asha O'Brien")]
    [InlineData("at player Seema", "Seema")]
    [InlineData("Add players Manish, Seema and Prasun", "Manish,Seema,Prasun")]
    [InlineData("add player मनीष", "मनीष")]
    public void Adds_players_by_voice(string said, string names)
    {
        var board = new ScoreBoardSession();
        Assert.NotNull(board.Hear(said));
        Assert.Equal(names, string.Join(',', board.Players.Select(p => p.Name)));
    }

    [Theory]
    [InlineData("Remove Prasun")]
    [InlineData("remove player prasoon")]
    [InlineData("Delete Prasun, please")]
    public void Removes_players_by_voice_and_undo_brings_them_back(string said)
    {
        var board = Board("1\nPrasun|5\nSeema|1");
        Assert.Contains("Goodbye, Prasun", board.Hear(said));
        Assert.Single(board.Players);
        Assert.Equal("Prasun is back, with every point.", board.Run("undo"));
        Assert.Equal("1\nPrasun|5\nSeema|1", board.Save());
    }

    [Theory]
    [InlineData("Prasun, Round 1, 5", 1, 5)]
    [InlineData("prasoon round one five", 1, 5)]
    [InlineData("Prasun round 1:5", 1, 5)]
    [InlineData("Prasun round 15", 1, 5)]
    [InlineData("Prasun round 1 20", 1, 20)]
    [InlineData("Prasun round 120", 1, 20)]
    [InlineData("Prasun round one twenty five", 1, 25)]
    [InlineData("Prasun round one hundred", 1, 100)]
    [InlineData("Prasun round 2 one hundred and five", 2, 105)]
    [InlineData("Prasun round to for", 2, 4)]
    [InlineData("Prasun round 2 -5", 2, -5)]
    [InlineData("Prasun round 2 minus 5", 2, -5)]
    [InlineData("Prasun round 3 0", 3, 0)]
    [InlineData("Prasun round 3 3", 3, 3)]
    [InlineData("Prasun scored 5 points in round 2", 2, 5)]
    [InlineData("Prasun scored 8", 3, 8)]
    [InlineData("Round 1, Prasun, 5", 1, 5)]
    [InlineData("round two prasoon scored 20 points", 2, 20)]
    [InlineData("In round 2 Prasun got minus 5", 2, -5)]
    public void Fills_in_a_score_by_voice(string said, int round, int score)
    {
        var board = Board("3\nPrasun|,,\nSeema|,,");
        Assert.NotNull(board.Hear(said));
        Assert.Equal(score, board.Named("Prasun")!.Scores[round - 1]);
        Assert.Single(board.Named("Prasun")!.Scores, s => s is not null);
        Assert.DoesNotContain(board.Named("Seema")!.Scores, s => s is not null);
    }

    [Theory]
    [InlineData("Manish round 1 5")]
    [InlineData("Prasun won round 2")]
    [InlineData("Prasun is coming in 5 minutes")]
    [InlineData("Prasun round 2")]
    [InlineData("Prasun")]
    [InlineData("add some salt")]
    [InlineData("remove your shoes")]
    [InlineData("the next round is on me")]
    [InlineData("round 1")]
    [InlineData("round 1 Prasun")]
    [InlineData("round 1 Prasun round 2 5")]
    [InlineData("in round 2 we were 5")]
    [InlineData("is Prasun coming")]
    [InlineData("are you winning at work")]
    [InlineData("")]
    public async Task Chatter_changes_nothing(string said)
    {
        var host = await Host("2\nPrasun|,3\nSeema|,");
        Assert.Equal(CommandResult.NotAvailable, (await host.HearAsync(said)).Result);
        Assert.Equal("2\nPrasun|,3\nSeema|,", host.Session!.Save());
    }

    [Fact]
    public void A_round_that_has_not_started_is_explained()
    {
        var board = Board("2\nPrasun|,");
        Assert.Equal("There is no round 7 yet. Say next round first.", board.Hear("Prasun round 7 5"));
        Assert.Equal("2\nPrasun|,", board.Save());
    }

    [Fact]
    public void Names_that_only_sound_alike_stay_apart()
    {
        var board = Board("1\nRina|\nRima|\nPrasun|");
        board.Hear("Rima round 1 5");
        Assert.Equal("1\nRina|\nRima|5\nPrasun|", board.Save());
        Assert.Equal("Prasun is already playing.", board.AddPlayer(" prasun "));
    }

    [Theory]
    [InlineData("who is winning", "Seema", "12")]
    [InlineData("Who's winning?", "Seema", "12")]
    [InlineData("who is in the lead", "Seema", "12")]
    [InlineData("who has the most points", "Seema", "12")]
    [InlineData("who has the maximum score", "Seema", "12")]
    [InlineData("is Prasun winning", "Seema", "12")]
    [InlineData("who has the least points", "Manish", "minus 1")]
    [InlineData("is Seema losing", "Manish", "minus 1")]
    [InlineData("who is losing", "Manish", "minus 1")]
    [InlineData("who is loosing", "Manish", "minus 1")]
    [InlineData("what is Prasun's score", "Prasun", "8")]
    [InlineData("how many points does Prasun have", "Prasun", "8")]
    [InlineData("Prasoon score", "Prasun", "8")]
    [InlineData("what did Prasun score in round 2", "Prasun", "3")]
    [InlineData("what did Manish score in round 2", "Manish", "0")]
    public void Answers_questions(string question, string name, string total)
    {
        var board = Board("2\nPrasun|5,3\nSeema|2,10\nManish|-1,");
        var answer = Assert.Single(board.Answer(question)!);
        Assert.Contains(name, answer);
        Assert.Contains(total, answer);
    }

    [Theory]
    [InlineData("stats")]
    [InlineData("tell me everyone's score")]
    [InlineData("what is the score")]
    [InlineData("say all scores")]
    public void Gives_the_stats_of_everyone_from_the_top(string question)
    {
        var said = string.Join(' ', Board("2\nPrasun|5,3\nSeema|2,10\nManish|,").Answer(question)!);
        Assert.StartsWith("After 2 rounds. Seema, 12 points, best round 2 with 10. Prasun, 8 points, best round 1 with 5. Manish, 0 points.", said);
    }

    [Fact]
    public void A_blank_counts_as_0_until_it_is_filled_in()
    {
        var board = Board("2\nPrasun|-5,\nSeema|,");
        Assert.Equal("Seema", Assert.Single(board.Leaders).Name);
        Assert.Contains("Seema scored 0", board.Answer("what is Seema's score")![0]);
        Assert.Contains("Prasun, minus 5 points, best round 2 with 0.", board.Answer("stats")![0]);
        board.SetScore("Seema", 1, 7);
        Assert.Equal("Seema is back to 0 in round 1.", board.Run("undo"));
        Assert.Equal("2\nPrasun|-5,\nSeema|,", board.Save());
    }

    [Fact]
    public void Ties_and_empty_boards_are_handled_kindly()
    {
        Assert.Contains("Prasun and Seema", Board("1\nPrasun|5\nSeema|5\nRaj|1").Answer("who is winning")![0]);
        Assert.Contains("everybody has the same score", Board("1\nPrasun|5\nSeema|5").Answer("who is losing")![0], StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(Board("1\nPrasun|\nSeema|").Answer("who is winning"));
        Assert.Contains("Say add player", new ScoreBoardSession().Answer("who is winning")![0]);
    }

    [Fact]
    public void Everybody_gets_a_face_that_follows_the_game()
    {
        var board = Board("2\nPrasun|5,\nSeema|4,\nRaj|3,\nAsha|2,\nKabir|1,");
        Mood[] Moods() => [.. board.Players.Select(board.MoodOf)];
        Assert.Equal([Mood.Blushing, Mood.Goofy, Mood.Goofy, Mood.Goofy, Mood.Flexing], Moods());
        board.SetScore("Asha", 2, 5);
        board.SetScore("Raj", 2, 3);
        Assert.Equal([Mood.Slipping, Mood.Slipping, Mood.Cool, Mood.Blushing, Mood.Flexing], Moods());
        Assert.All(Board("1\nPrasun|\nSeema|").Players, p => Assert.Equal(Mood.Partying, Board("1\nPrasun|\nSeema|").MoodOf(p)));
        Assert.Equal(Mood.Partying, Board("1\nPrasun|5").MoodOf(Board("1\nPrasun|5").Players[0]));
    }

    [Theory]
    [InlineData("1\nPrasun|5\nSeema|1", "who is winning", true)]
    [InlineData("1\nPrasun|5\nSeema|1", "who is loosing", true)]
    [InlineData("1\nPrasun|5\nSeema|1", "stats", false)]
    [InlineData("1\nPrasun|5\nSeema|5", "who is winning", false)]
    [InlineData("1\nPrasun|5", "who is winning", false)]
    [InlineData("1\nPrasun|\nSeema|", "who is losing", false)]
    [InlineData("1", "who is winning", false)]
    public void Winner_and_loser_are_shown_when_there_are_both(string state, string question, bool shown) =>
        Assert.Equal(shown ? ScoreBoardSession.Podium : null, Board(state).SceneFor(question));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_picture_goes_away_by_itself_or_with_the_next_command(bool muted)
    {
        var store = new Store();
        store.Saved["score-board"] = "1\nPrasun|5\nSeema|1";
        var host = new GameHost([new ScoreBoardGame()], store, new Speaker()) { LeastSceneTime = TimeSpan.FromMilliseconds(50), Muted = muted };
        await host.InitializeAsync();
        await host.RunAsync("open-last");
        await host.HearAsync("who is winning");
        Assert.Equal(ScoreBoardSession.Podium, host.Scene);
        for (var i = 0; i < 100 && host.Scene is not null; i++)
            await Task.Delay(50);
        Assert.Null(host.Scene);

        await host.HearAsync("who is winning");
        await host.RunAsync("next-round");
        Assert.Null(host.Scene);
    }

    [Theory]
    [InlineData("Seema round 1 4", MomentKind.Good, 1)]
    [InlineData("Prasun round 1 6", MomentKind.Lead, 0)]
    [InlineData("Seema round 1 0", MomentKind.SoSo, 1)]
    [InlineData("Prasun round 1 -5", MomentKind.Bad, 0)]
    [InlineData("Raj round 1 1", MomentKind.Bad, 2)]
    [InlineData("who is winning", MomentKind.Winning, 1)]
    [InlineData("who is losing", MomentKind.Losing, 0)]
    [InlineData("remove Seema", MomentKind.Goodbye, 1)]
    [InlineData("add player Asha", MomentKind.Welcome, 3)]
    [InlineData("stats", MomentKind.Suspense, null)]
    public void Players_react_to_what_happens_to_them(string said, MomentKind kind, int? character)
    {
        var board = Board("1\nPrasun|0\nSeema|5\nRaj|");
        if (said.StartsWith("Raj") || said.Contains("losing"))
            board.SetScore("Raj", 1, 2);
        if (said.StartsWith("Raj"))
            board.SetScore("Prasun", 1, 3);
        board.TakeMoment();
        Assert.True(board.Hear(said) is not null || board.Answer(said) is not null);
        Assert.Equal(new Moment(kind, character), board.TakeMoment());
        Assert.Null(board.TakeMoment());
    }

    [Fact]
    public void Characters_stay_with_their_players()
    {
        var board = Board("1\nPrasun|\nSeema|\nRaj|");
        board.RemovePlayer("Prasun");
        Assert.Equal("1\nSeema||1\nRaj||2", board.Save());
        board.AddPlayer("Asha");
        Assert.Equal([1, 2, 0], Board(board.Save()).Players.Select(p => p.Character));
    }

    [Fact]
    public void Taking_the_lead_is_announced()
    {
        var board = Board("2\nPrasun|5,\nSeema|4,");
        Assert.Equal("Seema, 3 in round 2. Seema takes the lead!", board.SetScore("Seema", 2, 3));
        Assert.Equal("Seema, 4 in round 2.", board.SetScore("Seema", 2, 4));
    }

    [Fact]
    public void A_renamed_player_keeps_the_scores()
    {
        var board = Board("1\nPrasoon|5\nSeema|1");
        board.RenamePlayer("Prasoon", "prasun");
        Assert.Equal("Seema is already playing.", board.RenamePlayer("Prasun", "seema"));
        Assert.Equal("1\nPrasun|5\nSeema|1", board.Save());
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("61")]
    [InlineData("1\nPrasun|1,2")]
    [InlineData("1\nPrasun|x")]
    [InlineData("1\nPrasun|10000")]
    [InlineData("1\nPrasun|1\nprasun|2")]
    [InlineData("1\nPrasun|1|8")]
    [InlineData("1\nPrasun|1|x")]
    [InlineData("1\nPrasun|1|1|1")]
    [InlineData("1\n|1")]
    public void Damaged_saves_are_refused(string state) => Assert.Null(ScoreBoardSession.Restore(state));

    [Fact]
    public void A_full_board_still_fits_on_the_tv()
    {
        var board = new ScoreBoardSession();
        for (var i = 0; i < 25; i++)
            board.AddPlayer($"{i} {new string('x', 40)}|\n");
        for (var i = 0; i < 70; i++)
        {
            board.Run("next-round");
            foreach (var player in board.Players.ToArray())
                board.SetScore(player.Name, board.Rounds, -9999);
        }

        Assert.Equal(ScoreBoardSession.MostPlayers, board.Players.Count);
        Assert.Equal(ScoreBoardSession.MostRounds, board.Rounds);
        Assert.True(board.Save().Length < 10_000);
        Assert.NotNull(ScoreBoardSession.Restore(board.Save()));
        foreach (var question in new[] { "stats", "who is winning", "who is losing" })
            Assert.All(board.Answer(question)!, part => Assert.True(part.Length <= 200, part));
    }

    [Fact]
    public async Task Reset_keeps_the_players_and_start_new_does_not()
    {
        var host = await Host("2\nPrasun|5,3");
        await host.RunAsync("reset");
        await host.RunAsync("yes");
        Assert.Equal("1\nPrasun|", host.Session!.Save());
        await host.RunAsync("start-new");
        await host.RunAsync("yes");
        Assert.Equal("1", host.Session!.Save());
    }

    [Fact]
    public async Task A_spoken_score_is_saved_and_the_player_reacts()
    {
        var store = new Store();
        var speaker = new Speaker();
        var host = await Host("1\nPrasun|", store, speaker);
        await host.HearAsync("Prasun, Round 1, 5");
        Assert.Equal("1\nPrasun|5", store.Saved["score-board"]);
        Assert.Equal("Prasun, 5 in round 1.", speaker.Reacted[^1].Words);
        Assert.Equal(0, speaker.Reacted[^1].Reaction.Character);
        Assert.Same(speaker.Reacted[^1].Reaction, host.Reaction);

        await host.HearAsync("who is winning");
        Assert.Contains("Prasun", speaker.Reacted[^1].Words);
        await host.RunAsync("exit");
        Assert.Equal("Do you want to exit this game?", speaker.Plain[^1]);
        Assert.Null(host.Reaction);
    }

    [Fact]
    public async Task Games_are_chosen_by_name_on_the_home_screen()
    {
        var host = new GameHost([new TambolaGame(), new ScoreBoardGame()], new Store(), new Speaker());
        await host.InitializeAsync();
        await host.HearAsync("open scoreboard");
        Assert.Equal("score-board", host.Game.Id);
        Assert.Null(host.Session);
        await host.HearAsync("start tambola");
        Assert.IsType<TambolaSession>(host.Session);
        Assert.DoesNotContain(host.Commands, c => c.Id.StartsWith("choose-"));
    }

    [Fact]
    public async Task A_card_opens_the_start_screen_and_all_games_goes_back()
    {
        var host = new GameHost([new TambolaGame(), new ScoreBoardGame()], new Store(), new Speaker());
        await host.InitializeAsync();
        Assert.False(host.IsChosen);
        Assert.Equal(CommandResult.NotAvailable, (await host.RunAsync("all-games")).Result);

        await host.RunAsync("choose-score-board");
        Assert.True(host.IsChosen);
        await host.HearAsync("all games");
        Assert.False(host.IsChosen);

        await host.RunAsync("choose-score-board");
        await host.RunAsync("start-new");
        Assert.IsType<ScoreBoardSession>(host.Session);
        await host.RunAsync("exit");
        await host.RunAsync("yes");
        Assert.Null(host.Session);
        Assert.False(host.IsChosen);
    }

    [Fact]
    public async Task Choosing_another_game_drops_a_question_about_the_first()
    {
        var store = new Store();
        store.Saved["tambola"] = "4,8";
        var host = new GameHost([new TambolaGame(), new ScoreBoardGame()], store, new Speaker());
        await host.InitializeAsync();
        await host.RunAsync("start-new");
        Assert.NotNull(host.Asking);
        host.Select(host.Games[1]);
        Assert.Equal(CommandResult.NotAvailable, (await host.RunAsync("yes")).Result);
    }

    private static ScoreBoardSession Board(string state) => ScoreBoardSession.Restore(state)!;

    private static async Task<GameHost> Host(string state, Store? store = null, Speaker? speaker = null)
    {
        store ??= new();
        store.Saved["score-board"] = state;
        var host = new GameHost([new ScoreBoardGame()], store, speaker ?? new());
        await host.InitializeAsync();
        await host.RunAsync("open-last");
        return host;
    }

    private sealed class Store : ISessionStore
    {
        public Dictionary<string, string> Saved { get; } = [];
        public Task<string?> LoadAsync(string gameId) => Task.FromResult(Saved.GetValueOrDefault(gameId));

        public Task SaveAsync(string gameId, string state)
        {
            Saved[gameId] = state;
            return Task.CompletedTask;
        }
    }

    private sealed class Speaker : IAnnouncer
    {
        public List<string> Plain { get; } = [];
        public List<(string Words, Reaction Reaction)> Reacted { get; } = [];

        public Task SpeakAsync(string words)
        {
            Plain.Add(words);
            return Task.CompletedTask;
        }

        public Task SpeakAsync(string words, Reaction reaction)
        {
            Reacted.Add((words, reaction));
            return Task.CompletedTask;
        }

        public Task StopAsync() => Task.CompletedTask;
    }
}
