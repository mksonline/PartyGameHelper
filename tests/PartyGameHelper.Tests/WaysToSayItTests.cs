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
    private const string Won = "\nPrasun completed four corners\nSeema completed first row";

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

    [Theory]
    [InlineData("Tambola, recall the last five numbers", "The last 5 numbers, oldest first. 47, 90, 33, 8, 61.")]
    [InlineData("Tambola what were our last five", "The last 5 numbers, oldest first. 47, 90, 33, 8, 61.")]
    [InlineData("tell me all the numbers we've had", "7 numbers picked. 12, 5, 47, 90, 33, 8, 61.")]
    [InlineData("what have you called so far", "7 numbers picked. 12, 5, 47, 90, 33, 8, 61.")]
    [InlineData("start from the first number and read all", "7 numbers picked. 12, 5, 47, 90, 33, 8, 61.")]
    [InlineData("count of numbers left", "7 picked, 83 left.")]
    [InlineData("47 came or not", "Yes, 47 was picked.")]
    [InlineData("I missed the last five, what were they", "The last 5 numbers, oldest first. 47, 90, 33, 8, 61.")]
    [InlineData("rewind five numbers", "The last 5 numbers, oldest first. 47, 90, 33, 8, 61.")]
    [InlineData("what five numbers came out just now", "The last 5 numbers, oldest first. 47, 90, 33, 8, 61.")]
    [InlineData("tell everyone the last five numbers", "The last 5 numbers, oldest first. 47, 90, 33, 8, 61.")]
    [InlineData("what were the five numbers before", "The last 5 numbers, oldest first. 47, 90, 33, 8, 61.")]
    [InlineData("run through the last five numbers", "The last 5 numbers, oldest first. 47, 90, 33, 8, 61.")]
    [InlineData("the final three numbers", "The last 3 numbers, oldest first. 33, 8, 61.")]
    [InlineData("last couple of numbers", "The last 2 numbers, oldest first. 8, 61.")]
    [InlineData("I couldn't hear that", "The last number was 61.")]
    [InlineData("what did you call", "The last number was 61.")]
    [InlineData("I didn't catch the number", "The last number was 61.")]
    [InlineData("what was before that", "The number before 61 was 8.")]
    [InlineData("read the full list", "7 numbers picked. 12, 5, 47, 90, 33, 8, 61.")]
    [InlineData("recite every number so far", "7 numbers picked. 12, 5, 47, 90, 33, 8, 61.")]
    [InlineData("give me a recap", "7 numbers picked. 12, 5, 47, 90, 33, 8, 61.")]
    [InlineData("how many to go", "7 picked, 83 left.")]
    [InlineData("was 46 there", "No, 46 has not been picked.")]
    [InlineData("is 46 still left", "Yes, 46 is still left.")]
    [InlineData("is 47 still left", "No, 47 was picked.")]
    [InlineData("any winners yet", "Eh! No winners recorded yet.")]
    public async Task Tambola_more_questions(string said, string answer) => Assert.Equal(answer, await Answer(said));

    [Theory]
    [InlineData("Announce, the winners")]
    [InlineData("Hey Tambola, Announce, the winners")]
    [InlineData("Announce the winners, till now")]
    [InlineData("Hey Tambola announce the winners till now")]
    [InlineData("Say the Winners")]
    [InlineData("Hey Tambola say the winners")]
    [InlineData("Are there any winners")]
    [InlineData("Hey Tambola are there any winners")]
    [InlineData("announce winners")]
    [InlineData("announce the winner")]
    [InlineData("who are the winners")]
    [InlineData("who all have won")]
    [InlineData("who all won till now")]
    [InlineData("who has won so far")]
    [InlineData("did anybody win")]
    [InlineData("did anyone win anything yet")]
    [InlineData("do we have a winner")]
    [InlineData("do we have any winners yet")]
    [InlineData("have we got any winners")]
    [InlineData("is there a winner")]
    [InlineData("is there any winner so far")]
    [InlineData("tell me about the winners")]
    [InlineData("let me hear the winners")]
    [InlineData("let us know the winners")]
    [InlineData("let's hear the winners")]
    [InlineData("let's hear it for the winners")]
    [InlineData("please declare the winners")]
    [InlineData("declare the winners")]
    [InlineData("call out the winners")]
    [InlineData("shout out the winners")]
    [InlineData("read out the winners list")]
    [InlineData("read the winner list")]
    [InlineData("what's the winners list")]
    [InlineData("show winners")]
    [InlineData("winners")]
    [InlineData("winners please")]
    [InlineData("winners list please Tambola")]
    [InlineData("the winners so far")]
    [InlineData("list of winners")]
    [InlineData("list of all winners up to now")]
    [InlineData("list the prize winners")]
    [InlineData("recite the winners")]
    [InlineData("reveal the winners")]
    [InlineData("remind me who won")]
    [InlineData("remind us of the winners")]
    [InlineData("can you remind me who the winners are")]
    [InlineData("who took the prizes")]
    [InlineData("who got the prizes")]
    [InlineData("who got prizes")]
    [InlineData("who bagged the prizes")]
    [InlineData("who has claimed prizes")]
    [InlineData("which prizes are gone")]
    [InlineData("which prizes have been won")]
    [InlineData("what prizes have been claimed")]
    [InlineData("who are our lucky winners")]
    [InlineData("who are the champions")]
    [InlineData("name the winners")]
    [InlineData("name all of the winners")]
    [InlineData("give us the names of winners")]
    [InlineData("I want to know who won")]
    [InlineData("I would like to hear the winners")]
    [InlineData("do you know who won")]
    [InlineData("winner announcement")]
    [InlineData("announce results")]
    [InlineData("what are the results")]
    [InlineData("announce the results so far")]
    [InlineData("announce the winers")]
    [InlineData("announce the winner's")]
    [InlineData("announce the winners till date")]
    [InlineData("announce the winners again")]
    [InlineData("and the winners are")]
    [InlineData("winners till now")]
    [InlineData("who won till now")]
    [InlineData("tell everyone who the winners are")]
    [InlineData("any winner")]
    [InlineData("any body won")]
    [InlineData("anyone won yet")]
    [InlineData("Tambola, who's winning")]
    [InlineData("hey tambola winners")]
    [InlineData("okay tambola who has won so far please")]
    [InlineData("who else won")]
    [InlineData("have there been any winners")]
    [InlineData("may I know who won")]
    [InlineData("who has completed what so far")]
    [InlineData("is anybody a winner yet")]
    [InlineData("winners in this session")]
    [InlineData("who won in this session")]
    [InlineData("winners of the game")]
    [InlineData("what did everyone win")]
    [InlineData("let everybody know the winners")]
    [InlineData("speak out the winners")]
    public async Task Tambola_winners(string said)
    {
        Assert.Equal("Eh! No winners recorded yet.", await Answer(said));
        Assert.Equal("Prasun completed four corners. Seema completed first row.", await Answer(said, state: Picked + Won));
    }

    [Theory]
    [InlineData("how many winners are there", "2 wins so far. Prasun completed four corners. Seema completed first row.")]
    [InlineData("who was the last winner", "Seema completed first row.")]
    [InlineData("who won first", "Prasun completed four corners.")]
    [InlineData("Hey Tambola, who won first row till now", "Seema completed first row.")]
    [InlineData("is the full house gone", "Nobody has completed full house yet.")]
    [InlineData("did Seema win anything", "Seema completed first row.")]
    public async Task Tambola_which_winner(string said, string answer) => Assert.Equal(answer, await Answer(said, state: Picked + Won));

    [Theory]
    [InlineData("Seema completed first row")]
    [InlineData("Seema won")]
    [InlineData("announce Raj completed full house")]
    [InlineData("we have a winner")]
    [InlineData("I am the winner")]
    [InlineData("Raj wins")]
    [InlineData("who won the match yesterday")]
    [InlineData("who won the election")]
    [InlineData("did India win the match")]
    [InlineData("who is going to win")]
    [InlineData("I hope I win")]
    [InlineData("did you win")]
    [InlineData("winner winner chicken dinner")]
    [InlineData("everyone is a winner")]
    [InlineData("she got the prize in school")]
    [InlineData("who got the pizza")]
    [InlineData("who wants tea")]
    [InlineData("announce dinner")]
    [InlineData("are there any chips left")]
    [InlineData("are there any seats")]
    [InlineData("say hello to everyone")]
    [InlineData("who is there")]
    [InlineData("list the snacks")]
    [InlineData("how far have we got")]
    [InlineData("what have we got")]
    [InlineData("who got that")]
    [InlineData("who took it")]
    [InlineData("who's gone")]
    [InlineData("are we done")]
    [InlineData("is it finished")]
    [InlineData("have you finished")]
    [InlineData("is there any tea")]
    [InlineData("who are the winners of the match")]
    [InlineData("the winners of the world cup")]
    [InlineData("winners of yesterday")]
    [InlineData("who called first")]
    [InlineData("who is first")]
    [InlineData("what happened today")]
    [InlineData("what do we do now")]
    [InlineData("do we have any snacks")]
    [InlineData("let me know when done")]
    [InlineData("how many people are there")]
    [InlineData("how many players")]
    [InlineData("who came first")]
    [InlineData("we have winners")]
    [InlineData("is Raj among the winners")]
    [InlineData("what a winner")]
    [InlineData("nobody won")]
    [InlineData("the winner takes it all")]
    [InlineData("winners never quit")]
    [InlineData("who has the winning ticket")]
    [InlineData("who finished the cake")]
    [InlineData("are you a winner")]
    [InlineData("my team won")]
    public async Task Tambola_talk_about_winning_is_left_alone(string said)
    {
        Assert.Null(await Answer(said));
        Assert.Null(await Answer(said, state: Picked + Won));
    }

    [Theory]
    [InlineData("what is still left")]
    [InlineData("which ones haven't come yet")]
    public async Task Tambola_more_left(string said) 
    {
        await Answer(said);
        Assert.StartsWith("83 numbers left. 1, 2, 3, 4, 6,", _speaker.First);
    }

    [Theory]
    [InlineData("call out the next number", "tambola", "pick-next")]
    [InlineData("we are ready for the next one", "tambola", "pick-next")]
    [InlineData("continue", "tambola", "pick-next")]
    [InlineData("pick one more", "tambola", "pick-next")]
    [InlineData("can we start again", "tambola", "reset")]
    [InlineData("start again from zero", "score-board", "reset")]
    [InlineData("let's play again", "tambola", "reset")]
    [InlineData("start from scratch", "tambola", "reset")]
    [InlineData("I am done playing", "tambola", "exit")]
    [InlineData("take me back to the home screen", "tambola", "exit")]
    [InlineData("time for the next round", "score-board", "next-round")]
    [InlineData("round over", "score-board", "next-round")]
    [InlineData("this round is over", "score-board", "next-round")]
    [InlineData("finish this round", "score-board", "next-round")]
    [InlineData("end round", "score-board", "next-round")]
    [InlineData("start round 3", "score-board", "next-round")]
    [InlineData("on to round three", "score-board", "next-round")]
    [InlineData("round 3", "score-board", "next-round")]
    public async Task More_commands(string said, string game, string command)
    {
        var host = await Playing(game, game == "tambola" ? Picked : "2\nPrasun|5,3\nSeema|2,");
        await host.HearAsync(said);
        if (command is "reset" or "exit")
            Assert.Equal(command, host.Asking?.Id);
        else
            Assert.True(host.Session!.Save().StartsWith(command == "next-round" ? "3" : Picked + ","), host.Session.Save());
    }

    [Theory]
    [InlineData("we have a new player, Raj", "+Raj")]
    [InlineData("Raj is joining", "+Raj")]
    [InlineData("Raj wants to play", "+Raj")]
    [InlineData("put Raj in", "+Raj")]
    [InlineData("include Raj please", "+Raj")]
    [InlineData("can you add Raj", "+Raj")]
    [InlineData("Add Raj", "+Raj")]
    [InlineData("Seema is leaving", "-Seema")]
    [InlineData("Seema left the game", "-Seema")]
    [InlineData("get rid of Seema", "-Seema")]
    [InlineData("take Seema off the board", "-Seema")]
    [InlineData("Seema doesn't want to play anymore", "-Seema")]
    [InlineData("Seema had 9 in round 1", "Seema 9,")]
    [InlineData("Seema scored seven this time", "Seema 2,7")]
    [InlineData("write down 7 for Seema", "Seema 2,7")]
    [InlineData("log seven for Seema", "Seema 2,7")]
    [InlineData("Seema round one should be 9", "Seema 9,")]
    [InlineData("Seema gets a bonus of 5", "Seema 2,5")]
    [InlineData("Manish loses 2 points", "Manish 4,4")]
    [InlineData("take away 3 points from Manish", "Manish 4,3")]
    [InlineData("take 5 off Manish", "Manish 4,1")]
    [InlineData("Prasun 5, Seema 6, Manish 7", "Prasun 5,5;Seema 2,6;Manish 4,7")]
    [InlineData("Prasun got 5 and Seema got 6", "Prasun 5,5;Seema 2,6;Manish 4,6")]
    [InlineData("round 1 Prasun 1 Seema 0 Manish 8", "Prasun 1,3;Seema 0,;Manish 8,6")]
    [InlineData("5 for Prasun, 6 for Seema and nothing for Manish", "Prasun 5,5;Seema 2,6;Manish 4,0")]
    [InlineData("in round two Prasun scored minus 2 and Seema scored 10", "Prasun 5,-2;Seema 2,10;Manish 4,6")]
    [InlineData("Raj is also playing", "+Raj")]
    [InlineData("Raj will play", "+Raj")]
    [InlineData("Raj will join us", "+Raj")]
    [InlineData("let Raj play", "+Raj")]
    [InlineData("Can Raj join us please", "+Raj")]
    [InlineData("Seema has left", "-Seema")]
    [InlineData("Seema quit", "-Seema")]
    [InlineData("Seema is out of the game", "-Seema")]
    [InlineData("everyone gets 5", "Prasun 5,5;Seema 2,5;Manish 4,5")]
    [InlineData("everybody got 5 points", "Prasun 5,5;Seema 2,5;Manish 4,5")]
    [InlineData("all players get 5", "Prasun 5,5;Seema 2,5;Manish 4,5")]
    [InlineData("5 for everyone", "Prasun 5,5;Seema 2,5;Manish 4,5")]
    [InlineData("everyone got 3 in round 1", "Prasun 3,3;Seema 3,;Manish 3,6")]
    [InlineData("Seema and Prasun got 5 each", "Prasun 5,5;Seema 2,5;Manish 4,6")]
    [InlineData("Seema and Prasun both got 5", "Prasun 5,5;Seema 2,5;Manish 4,6")]
    [InlineData("Prasoon 6", "Prasun 5,6")]
    [InlineData("person 6", "Prasun 5,6")]
    [InlineData("Person, round 1, 9", "Prasun 9,3")]
    [InlineData("Seema 5, Seema 5", "Seema 2,5")]
    public async Task Score_board_more_changes(string said, string expected)
    {
        var host = await Playing("score-board", "2\nPrasun|5,3\nSeema|2,\nManish|4,6");
        await host.HearAsync(said);
        var board = Board(host);
        if (expected[0] == '+')
            Assert.Equal(["Prasun", "Seema", "Manish", expected[1..]], board.Players.Select(p => p.Name));
        else if (expected[0] == '-')
            Assert.Equal(["Prasun", "Manish"], board.Players.Select(p => p.Name));
        else
            Assert.All(expected.Split(';'), one => Assert.Equal(one, $"{one.Split(' ')[0]} {string.Join(',', board.Named(one.Split(' ')[0])!.Scores)}"));

        await host.HearAsync("undo that");
        Assert.Equal("2\nPrasun|5,3\nSeema|2,\nManish|4,6".Split('\n').Select(l => l.Split('|')[0]).Skip(1).Order(), board.Players.Select(p => p.Name).Order());
        Assert.Equal([5, 3], board.Named("Prasun")!.Scores);
        Assert.Equal([2, null], board.Named("Seema")!.Scores);
        Assert.Equal([4, 6], board.Named("Manish")!.Scores);
    }

    [Theory]
    [InlineData("rename Seema to Sima")]
    [InlineData("change Seema's name to Sima")]
    [InlineData("change the name of Seema to Sima")]
    [InlineData("Seema's name is Sima")]
    public async Task Score_board_renames(string said)
    {
        var host = await Playing("score-board", "2\nPrasun|5,3\nSeema|2,");
        await host.HearAsync(said);
        Assert.Equal([2, null], Board(host).Named("Sima")!.Scores);
        Assert.Null(Board(host).Named("Seema"));
    }

    [Fact]
    public async Task Score_board_adds_several_players_and_removes_this_round()
    {
        var host = await Playing("score-board", "2\nPrasun|5,3\nSeema|2,");
        await host.HearAsync("add Raj, Asha and Ben");
        Assert.Equal(["Prasun", "Seema", "Raj", "Asha", "Ben"], Board(host).Players.Select(p => p.Name));
        await host.HearAsync("cancel this round");
        Assert.Equal(1, Board(host).Rounds);
    }

    [Theory]
    [InlineData("who's the champion", "Manish is winning, with 10 points.")]
    [InlineData("who is losing badly", "Seema is last, with 2 points. Go, Seema, go!")]
    [InlineData("how much did Manish score last round", "Manish scored 6 in round 2.")]
    [InlineData("who won the last round", "Manish won round 2, with 6.")]
    [InlineData("how far behind is Seema", "Seema is number 3 of 3, with 2 points.")]
    [InlineData("what did Prasun get in the previous round", "Prasun scored 5 in round 1.")]
    [InlineData("tell me how much Manish has", "Manish scored 10.")]
    [InlineData("how did everyone do in round 2", "Round 2. Manish, 6. Prasun, 3.")]
    [InlineData("what's Manish on", "Manish scored 10.")]
    [InlineData("announce the winner", "Manish is winning, with 10 points.")]
    [InlineData("Hey Score Board, announce the winners till now", "Manish is winning, with 10 points.")]
    [InlineData("are there any winners", "Manish is winning, with 10 points.")]
    [InlineData("declare the winner", "Manish is winning, with 10 points.")]
    [InlineData("who hasn't scored yet", "Seema has no score in round 2 yet.")]
    [InlineData("who is left in this round", "Seema has no score in round 2 yet.")]
    [InlineData("who hasn't scored in round 1", "Everybody has a score in round 1.")]
    public async Task Score_board_more_questions(string said, string answer) =>
        Assert.Equal(answer, await Answer(said, "score-board", "2\nPrasun|5,3\nSeema|2,\nManish|4,6"));

    [Theory]
    [InlineData("where do we stand")]
    [InlineData("show me the leaderboard")]
    [InlineData("the score")]
    [InlineData("rankings")]
    public async Task Everyones_score(string said) =>
        Assert.StartsWith("After 2 rounds.", await Answer(said, "score-board", "2\nPrasun|5,3\nSeema|2,\nManish|4,6"));

    [Theory]
    [InlineData("tambola", Picked)]
    [InlineData("score-board", "2\nPrasun|5,3\nSeema|2,\nManish|4,6")]
    public async Task More_chatter_is_left_alone(string game, string state)
    {
        foreach (var said in (string[])
        [
            "who won the match yesterday", "last night was fun", "I need just one more", "what's the next movie", "we have five numbers left on my ticket",
            "my last number was 5", "he is out", "next week is my birthday", "how many people are coming", "don't exit", "do not start again", "is it over",
            "give me the number of the pizza place", "pass me the last piece", "Seema is getting tea", "Manish has two sisters", "give Seema 2 samosas",
            "Prasun will be back in 5 minutes", "Seema go next", "who is hungry", "add more ice", "add sugar", "put it in", "put milk in", "remove your shoes",
            "Manish turned 30", "one more round of drinks", "call Manish at 5", "Prasun don't cheat", "take Seema home", "Seema left her phone", "she is joining",
            "he wants to play", "Everyone is joining", "Seema and Manish have 2 kids", "Prasun is 40 and Seema is 38", "go on", "keep going", "I am leaving",
            "tell everyone dinner is ready", "everyone wants 5", "everybody have 2 samosas", "all 5 of us are here", "both of you come here", "can you join", "let me play", "the music will play", "my name is Raj", "Raj will play cricket", "who left", "who left the door open", "any biscuits left", "the winner takes it all", "add salt and pepper", "that person is tall", "one person is missing", "who is that person", "round of applause", "I didn't hear the next question", "I missed the next round", "number", "Prasun and Seema are number 1",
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
        private string? _last;

        public string? First { get; private set; }

        public string? Last
        {
            get => _last;
            set
            {
                First = _last is null ? value : First;
                _last = value;
            }
        }

        public Task SpeakAsync(string words)
        {
            Last = words;
            return Task.CompletedTask;
        }

        public Task StopAsync() => Task.CompletedTask;
    }
}
