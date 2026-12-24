using PartyGameHelper.Core;
using PartyGameHelper.Games.ScoreBoard;
using PartyGameHelper.Games.Tambola;

namespace PartyGameHelper.Tests;

/// <summary>
/// People word the same thing in many ways, and recognizers add mistakes of their own. Every sentence here goes in the
/// way a microphone brings it, through <see cref="GameHost.HearAsync"/>. Add the ones that turn out not to be understood.
/// </summary>
public class WaysToSayItTests
{
    private const string Picked = "12,5,47,90,33,8,61";

    [Theory]
    [InlineData("Hey Tambola, what are last 5 digits")]
    [InlineData("Tambola say last 5 numbers")]
    [InlineData("Las t5 numbers")]
    [InlineData("Go back 5 numbers selected and tell me all these numbers")]
    [InlineData("last5 numbers")]
    [InlineData("last five")]
    [InlineData("hey tombola last five numbers please")]
    [InlineData("okay tambola can you tell me the last five numbers")]
    [InlineData("what were the previous five numbers")]
    [InlineData("could you repeat the last 5 numbers for us")]
    [InlineData("I want to know the last 5 numbers")]
    [InlineData("I didn't hear the last 5 numbers")]
    [InlineData("which 5 numbers came last")]
    [InlineData("show me the 5 most recent numbers")]
    [InlineData("give me five latest numbers")]
    [InlineData("the last 5 numbers that were called")]
    [InlineData("tell the last 5 numbers again Tambola")]
    [InlineData("lost 5 numbers")]
    [InlineData("say last 5 nos")]
    [InlineData("read back the last 5 numbers")]
    [InlineData("go back 5")]
    [InlineData("what are the last 5 numbers you picked")]
    [InlineData("um what was the last 5 number")]
    public async Task Tambola_last_five(string said) =>
        Assert.Equal("The last 5 numbers, oldest first. 47, 90, 33, 8, 61.", await Answer(said));

    [Theory]
    [InlineData("what was the last number")]
    [InlineData("what's the number")]
    [InlineData("which number was it")]
    [InlineData("what was that")]
    [InlineData("come again")]
    [InlineData("say that number again")]
    [InlineData("repeat please")]
    [InlineData("can you repeat the number")]
    [InlineData("sorry, what was the number")]
    [InlineData("hey Tambola which number did you pick")]
    [InlineData("what is the current number")]
    [InlineData("last number")]
    [InlineData("pardon")]
    [InlineData("I missed the last number")]
    [InlineData("what number came last")]
    public async Task Tambola_last_number(string said) => Assert.Equal("The last number was 61.", await Answer(said));

    [Theory]
    [InlineData("say all numbers")]
    [InlineData("Tambola, read all the numbers picked so far")]
    [InlineData("which numbers have come")]
    [InlineData("tell me every number from the beginning")]
    [InlineData("what are all the digits selected till now")]
    [InlineData("list the numbers")]
    [InlineData("read out the whole list")]
    [InlineData("what numbers are out")]
    [InlineData("which numbers are done")]
    [InlineData("numbers called so far")]
    [InlineData("can you go through all the numbers again")]
    public async Task Tambola_all_numbers(string said) =>
        Assert.Equal("7 numbers picked. 12, 5, 47, 90, 33, 8, 61.", await Answer(said));

    [Theory]
    [InlineData("was 47 picked", "Yes, 47 was picked.")]
    [InlineData("has 47 come", "Yes, 47 was picked.")]
    [InlineData("Tambola did 47 come out already", "Yes, 47 was picked.")]
    [InlineData("is forty seven done", "Yes, 47 was picked.")]
    [InlineData("did you call number 48", "No, 48 has not been picked.")]
    [InlineData("have you picked 48 yet", "No, 48 has not been picked.")]
    [InlineData("check if 48 is out", "No, 48 has not been picked.")]
    [InlineData("check 48", "No, 48 has not been picked.")]
    [InlineData("how many left", "7 picked, 83 left.")]
    [InlineData("how many numbers are remaining", "7 picked, 83 left.")]
    [InlineData("how many have come so far", "7 picked, 83 left.")]
    [InlineData("how many more numbers to go", "7 picked, 83 left.")]
    [InlineData("first 3 numbers", "The first 3 numbers. 12, 5, 47.")]
    [InlineData("what was the first number", "The first number was 12.")]
    [InlineData("what was the third number", "Number 3 to be picked was 47.")]
    [InlineData("second last number", "The number before 61 was 8.")]
    [InlineData("what was the previous number", "The number before 61 was 8.")]
    [InlineData("which number came before this one", "The number before 61 was 8.")]
    [InlineData("what was the number before that", "The number before 61 was 8.")]
    public async Task Tambola_other_questions(string said, string answer) => Assert.Equal(answer, await Answer(said));

    [Theory]
    [InlineData("Hey Tambola, next number")]
    [InlineData("Tambola next")]
    [InlineData("next number Tambola")]
    [InlineData("can you pick the next number please")]
    [InlineData("I want the next number")]
    [InlineData("select next number")]
    [InlineData("choose another number")]
    [InlineData("draw the next number for us")]
    [InlineData("what is the next number")]
    [InlineData("tell me the next number")]
    [InlineData("go to the next number")]
    [InlineData("okay next one")]
    [InlineData("pick a random number")]
    [InlineData("call the next number now")]
    [InlineData("pick next digit")]
    [InlineData("nest number")]
    [InlineData("pic next number")]
    [InlineData("let's have the next number")]
    [InlineData("one more number")]
    public async Task Tambola_next(string said)
    {
        var host = await Playing("tambola", Picked);
        await host.HearAsync(said);
        Assert.Equal("8 of 90 picked", host.Session!.Summary);
    }

    [Theory]
    [InlineData("exit", "Hey Tambola, exit")]
    [InlineData("exit", "I want to quit the game")]
    [InlineData("exit", "leave this game")]
    [InlineData("exit", "end the game")]
    [InlineData("exit", "stop the game")]
    [InlineData("exit", "can you close Tambola")]
    [InlineData("exit", "exit from the game")]
    [InlineData("exit", "let's stop playing")]
    [InlineData("reset", "restart the game")]
    [InlineData("reset", "clear all numbers")]
    [InlineData("reset", "reset everything")]
    [InlineData("reset", "please start the game again")]
    [InlineData("reset", "Tambola reset")]
    [InlineData("start-new", "let's start a new game")]
    [InlineData("start-new", "begin a fresh session")]
    [InlineData("start-new", "I'd like to play a new game")]
    public async Task Commands_that_ask_first(string id, string said)
    {
        var host = await Playing("tambola", Picked);
        await host.HearAsync(said);
        Assert.Equal(id, host.Asking?.Id);
        Assert.Equal(Picked, host.Session!.Save());
    }

    [Theory]
    [InlineData("yes please", true)]
    [InlineData("yes, exit the game", true)]
    [InlineData("yeah go ahead", true)]
    [InlineData("yes I'm sure", true)]
    [InlineData("yup", true)]
    [InlineData("of course", true)]
    [InlineData("no, don't exit", false)]
    [InlineData("nah", false)]
    [InlineData("no I don't want to", false)]
    [InlineData("no no no", false)]
    [InlineData("let's keep playing", false)]
    [InlineData("not now", false)]
    public async Task Yes_and_no(string said, bool yes)
    {
        var host = await Playing("tambola", Picked);
        await host.RunAsync("exit");
        await host.HearAsync(said);
        Assert.Null(host.Asking);
        Assert.Equal(yes, host.Session is null);
    }

    [Theory]
    [InlineData("yes and no")]
    [InlineData("yes but not now")]
    [InlineData("yesterday")]
    [InlineData("he said yes to her")]
    [InlineData("okay")]
    public async Task A_half_yes_exits_nothing(string said)
    {
        var host = await Playing("tambola", Picked);
        await host.RunAsync("exit");
        await host.HearAsync(said);
        Assert.NotNull(host.Session);
    }

    [Theory]
    [InlineData("open the last game", "tambola")]
    [InlineData("continue the previous session", "tambola")]
    [InlineData("continue where we left off", "tambola")]
    [InlineData("Hey Tambola resume the game", "tambola")]
    [InlineData("can you load my saved game", "tambola")]
    [InlineData("score board, open last session", "score-board")]
    [InlineData("resume score board", "score-board")]
    public async Task Opens_the_last_session(string said, string game)
    {
        var host = await Home();
        await host.HearAsync(said);
        Assert.Equal(game, host.Game.Id);
        Assert.True(host.Session?.HasProgress);
    }

    [Theory]
    [InlineData("I want to play score board", "score-board")]
    [InlineData("show me the scoreboard", "score-board")]
    [InlineData("open tombola please", "tambola")]
    [InlineData("let's play Tambola", "tambola")]
    [InlineData("go to the score card", "score-board")]
    public async Task Chooses_a_game(string said, string game)
    {
        var host = await Home();
        await host.HearAsync(said);
        Assert.Equal(game, host.Game.Id);
        Assert.True(host.IsChosen);
        await host.HearAsync("take me back to the games");
        Assert.False(host.IsChosen);
    }

    [Theory]
    [InlineData("Hey score board add player Raj", "Raj")]
    [InlineData("add a player called Raj", "Raj")]
    [InlineData("can you add a new player named Raj", "Raj")]
    [InlineData("add Raj to the game", "Raj")]
    [InlineData("add Raj as a player", "Raj")]
    [InlineData("please add players Raj and Asha to the board", "Raj,Asha")]
    [InlineData("new player Raj", "Raj")]
    public async Task Score_board_adds(string said, string names)
    {
        var host = await Playing("score-board", "2\nPrasun|5,3\nSeema|2,");
        await host.HearAsync(said);
        Assert.Equal("Prasun,Seema," + names, string.Join(',', Board(host).Players.Select(p => p.Name)));
    }

    [Theory]
    [InlineData("scoreboard remove Seema")]
    [InlineData("take out Seema")]
    [InlineData("remove Seema from the game")]
    [InlineData("can you delete the player Seema")]
    [InlineData("kick Seema out")]
    public async Task Score_board_removes(string said)
    {
        var host = await Playing("score-board", "2\nPrasun|5,3\nSeema|2,");
        await host.HearAsync(said);
        Assert.Equal("Prasun", Assert.Single(Board(host).Players).Name);
    }

    [Theory]
    [InlineData("Hey score board, Seema 7", 2, 7)]
    [InlineData("give Seema 7 points", 2, 7)]
    [InlineData("add 7 points to Seema", 2, 7)]
    [InlineData("7 points for Seema", 2, 7)]
    [InlineData("Seema got seven points in this round", 2, 7)]
    [InlineData("Seema's score is 7", 2, 7)]
    [InlineData("Seema's score in round 2 is 7", 2, 7)]
    [InlineData("set Seema's score to 7 in round 2", 2, 7)]
    [InlineData("put 7 for Seema in the second round", 2, 7)]
    [InlineData("change Seema round 1 to 7", 1, 7)]
    [InlineData("Seema scored 7 in the first round", 1, 7)]
    [InlineData("in the 1st round Seema made 7", 1, 7)]
    [InlineData("can you add 3 to Seema in round 1", 1, 5)]
    [InlineData("Seema got nothing", 2, 0)]
    [InlineData("Seema got zero this round", 2, 0)]
    public async Task Score_board_scores(string said, int round, int score)
    {
        var host = await Playing("score-board", "2\nPrasun|5,3\nSeema|2,");
        await host.HearAsync(said);
        Assert.Equal(score, Board(host).Named("Seema")!.Scores[round - 1]);
        Assert.Equal([5, 3], Board(host).Named("Prasun")!.Scores);
    }

    [Theory]
    [InlineData("start another round")]
    [InlineData("let's go to the next round")]
    [InlineData("score board next round please")]
    [InlineData("one more round")]
    [InlineData("begin new round")]
    [InlineData("nest round")]
    public async Task Score_board_next_round(string said)
    {
        var host = await Playing("score-board", "2\nPrasun|5,3\nSeema|2,");
        await host.HearAsync(said);
        Assert.Equal(3, Board(host).Rounds);
    }

    [Theory]
    [InlineData("Hey scoreboard, who's winning", "Prasun is winning, with 8 points.")]
    [InlineData("tell me who is on top", "Prasun is winning, with 8 points.")]
    [InlineData("who is number one", "Prasun is winning, with 8 points.")]
    [InlineData("who has got the highest points", "Prasun is winning, with 8 points.")]
    [InlineData("who's coming last", "Seema is last, with 2 points. Go, Seema, go!")]
    [InlineData("who has scored the least", "Seema is last, with 2 points. Go, Seema, go!")]
    [InlineData("how is Seema doing", "Seema scored 2.")]
    [InlineData("tell me Seema's total", "Seema scored 2.")]
    [InlineData("how much has Seema scored so far", "Seema scored 2.")]
    [InlineData("what did Prasun get in the first round", "Prasun scored 5 in round 1.")]
    [InlineData("what is Seema's position", "Seema is number 2 of 2, with 2 points.")]
    [InlineData("which place is Prasun in", "Prasun is number 1 of 2, with 8 points.")]
    [InlineData("who won round 1", "Prasun won round 1, with 5.")]
    [InlineData("who scored the most in the second round", "Prasun won round 2, with 3.")]
    [InlineData("which round is it", "This is round 2.")]
    [InlineData("how many rounds have we played", "This is round 2.")]
    [InlineData("who is playing", "2 players: Prasun and Seema.")]
    [InlineData("how many players are there", "2 players: Prasun and Seema.")]
    public async Task Score_board_questions(string said, string answer) =>
        Assert.Equal(answer, await Answer(said, "score-board", "2\nPrasun|5,3\nSeema|2,"));

    [Theory]
    [InlineData("tambola", Picked)]
    [InlineData("score-board", "2\nPrasun|5,3\nSeema|2,")]
    public async Task Chatter_is_left_alone(string game, string state)
    {
        foreach (var said in (string[])
        [
            "who is sitting next to you", "me next", "I go next", "next time we play at my place", "pick up the phone",
            "don't pick the next number", "do not reset", "pick 47", "call your mother", "take another one", "give me five",
            "I have 47", "last one to finish buys dinner", "I will exit in a minute", "the last five minutes were fun",
            "go back home", "my house number is 47", "hey", "hey there", "tambola", "score board", "Tambola is fun",
            "Hey Google, what is the weather", "Prasun is coming in 5 minutes", "Prasun is 5 years old", "Seema has 2 kids",
            "add some salt", "five people for dinner", "this round is on me", "can you pass the salt", "it was the last piece",
            "next to me", "number please your phone", "what are you doing", "is it your turn", "Seema please sit down", "want some more",
        ])
        {
            var host = await Playing(game, state);
            Assert.True((await host.HearAsync(said)).Result == CommandResult.NotAvailable, $"“{said}” did something: {_speaker.Last}");
            Assert.Equal(state, host.Session!.Save());
            Assert.Null(host.Asking);
        }
    }

    private readonly Speaker _speaker = new();

    private static ScoreBoardSession Board(GameHost host) => (ScoreBoardSession)host.Session!;

    private async Task<string?> Answer(string said, string game = "tambola", string state = Picked)
    {
        var host = await Playing(game, state);
        _speaker.Last = null;
        await host.HearAsync(said);
        Assert.Equal(state, host.Session!.Save());
        return _speaker.Last;
    }

    private async Task<GameHost> Playing(string game, string state)
    {
        var host = await Home(new() { [game] = state });
        await host.RunAsync($"choose-{game}");
        await host.RunAsync("open-last");
        return host;
    }

    private async Task<GameHost> Home(Dictionary<string, string>? saved = null)
    {
        saved ??= new() { ["tambola"] = Picked, ["score-board"] = "1\nPrasun|5" };
        var host = new GameHost([new TambolaGame(), new ScoreBoardGame()], new Store(saved), _speaker) { LeastSceneTime = TimeSpan.Zero };
        await host.InitializeAsync();
        return host;
    }

    private sealed class Store(Dictionary<string, string> saved) : ISessionStore
    {
        public Task<string?> LoadAsync(string gameId) => Task.FromResult(saved.GetValueOrDefault(gameId));
        public Task SaveAsync(string gameId, string state) => Task.CompletedTask;
    }

    private sealed class Speaker : IAnnouncer
    {
        public string? Last { get; set; }

        public Task SpeakAsync(string words)
        {
            Last = words;
            return Task.CompletedTask;
        }

        public Task StopAsync() => Task.CompletedTask;
    }
}
