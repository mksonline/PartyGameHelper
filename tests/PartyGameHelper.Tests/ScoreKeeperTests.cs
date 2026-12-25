using PartyGameHelper.Games.Tambola;

namespace PartyGameHelper.Tests;

public class ScoreKeeperTests
{
    private static readonly string[] Wins = ["Prasun completed four corners", "Seema completed first row", "Manish completed second row"];

    [Theory]
    [InlineData("Prasun, completed 4 corners", "Prasun completed four corners")]
    [InlineData("seema completed first row", "Seema completed first row")]
    [InlineData("Manish completed 2nd row", "Manish completed second row")]
    [InlineData("Manish has won the bottom line", "Manish completed third row")]
    [InlineData("Full house goes to Seema and Raj", "Seema and Raj completed full house")]
    [InlineData("the winner of early 5 is Asha O'Brien", "Asha O'Brien completed early five")]
    [InlineData("Raj completed the second full house", "Raj completed second full house")]
    [InlineData("Raj got first full house", "Raj completed full house")]
    [InlineData("Raj's got the full house", "Raj completed full house")]
    [InlineData("Seema has completed the first line of the ticket", "Seema completed first row")]
    [InlineData("Seema has won early five prize", "Seema completed early five")]
    [InlineData("and the full house goes to Seema", "Seema completed full house")]
    [InlineData("Raj won the lucky star", "Raj won the lucky star")]
    [InlineData("Prasun completed 4 corners Seema completed first row", "Prasun completed 4 corners Seema completed first row")]
    public void Writes_a_standard_sentence(string said, string saved) => Assert.Equal(saved, TambolaScore.Write([said], out _));

    [Fact]
    public void Prefers_the_guess_that_names_a_prize() =>
        Assert.Equal("Seema completed first row", TambolaScore.Write(["Seema completed first road", "Seema completed first row"], out _));

    [Fact]
    public void Saves_nothing_without_a_name_or_words()
    {
        var session = new TambolaSession();
        Assert.Equal("Who completed first row? Say the name too.", session.RecordWin(["completed first row"]));
        Assert.Equal("I didn't hear a winner. Keep holding the button while you speak, then let go.", session.RecordWin([]));
        Assert.Empty(session.Wins);
    }

    [Theory]
    [InlineData("Announce the winners")]
    [InlineData("Hey Tambola, are there any winners")]
    [InlineData("who won first row")]
    public void A_question_is_answered_and_never_saved(string said)
    {
        var session = new TambolaSession();
        session.RecordWin(["Seema completed first row"]);
        Assert.Equal("Seema completed first row.", session.RecordWin([said]));
        Assert.Single(session.Wins);
    }

    [Theory]
    [InlineData("the winners are Raj")]
    [InlineData("Raj is the winner of the lucky star")]
    [InlineData("winner Raj first row")]
    [InlineData("first row is done by Raj")]
    [InlineData("first row Raj")]
    [InlineData("Raj took first row")]
    public void An_announcement_is_never_taken_for_a_question(string said)
    {
        var session = new TambolaSession();
        Assert.StartsWith("Saved.", session.RecordWin([said]));
        Assert.Contains("Raj", Assert.Single(session.Wins));
    }

    [Fact]
    public void Saves_a_win_once_and_can_take_it_back()
    {
        var session = new TambolaSession();
        Assert.Equal("Saved. Seema completed first row.", session.RecordWin(["seema completed first row"]));
        Assert.Equal("Already saved. Seema completed first row.", session.RecordWin(["Seema won 1st line"]));
        Assert.Single(session.Wins);
        Assert.Equal("Removed. Seema completed first row.", session.RemoveWin("Seema completed first row"));
        Assert.Empty(session.Wins);
    }

    [Fact]
    public void Winners_come_back_with_the_saved_session()
    {
        var session = TambolaSession.Restore("4,8,15")!;
        Assert.Empty(session.Wins);
        foreach (var win in Wins)
            session.RecordWin([win]);

        var again = TambolaSession.Restore(session.Save())!;
        Assert.Equal([4, 8, 15], again.Picked);
        Assert.Equal(Wins, again.Wins);
    }

    [Fact]
    public void A_full_list_still_fits_on_the_tv()
    {
        var session = new TambolaSession();
        for (var i = 0; i < 60; i++)
            session.RecordWin([$"{i} {new string('x', 200)}"]);
        while (!session.IsOver)
            session.Run("pick-next");

        Assert.True(session.Save().Length < 10_000);
        Assert.All(session.Answer("who won")!, part => Assert.True(part.Length <= 200));
    }

    [Theory]
    [InlineData("who won what", "Prasun completed four corners. Seema completed first row. Manish completed second row.")]
    [InlineData("who won", "Prasun completed four corners. Seema completed first row. Manish completed second row.")]
    [InlineData("can you tell me the names of all the winners", "Prasun completed four corners. Seema completed first row. Manish completed second row.")]
    [InlineData("What's the score?", "Prasun completed four corners. Seema completed first row. Manish completed second row.")]
    [InlineData("who completed the 1st row", "Seema completed first row.")]
    [InlineData("who's the winner of first row", "Seema completed first row.")]
    [InlineData("who got second full house", "Nobody has completed second full house yet.")]
    [InlineData("has anyone won full house", "Nobody has completed full house yet.")]
    [InlineData("what did Prasun win", "Prasun completed four corners.")]
    public void Says_who_won_what(string question, string answer) => Assert.Equal([answer], TambolaScore.Answer(question, Wins)!);

    [Theory]
    [InlineData("who won the match yesterday")]
    [InlineData("did you win")]
    [InlineData("who is sitting next to you")]
    [InlineData("Seema completed first row")]
    [InlineData("say all numbers")]
    [InlineData("what was the last number selected")]
    public void Leaves_other_talk_alone(string words) => Assert.Null(TambolaScore.Answer(words, Wins));

    [Fact]
    public void Says_so_when_nobody_has_won() =>
        Assert.Equal(["Eh! No winners recorded yet."], new TambolaSession().Answer("who won what")!);
}
