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
    [InlineData("Raj won the lucky star", "Raj completed lucky star")]
    [InlineData("Raj completed third column", "Raj completed third column")]
    [InlineData("Raj won column 4", "Raj completed fourth column")]
    [InlineData("Raj completed line one", "Raj completed first row")]
    [InlineData("Seema completed corners", "Seema completed four corners")]
    [InlineData("Seema got all four corners", "Seema completed four corners")]
    [InlineData("house goes to Seema", "Seema completed full house")]
    [InlineData("okay so Seema won the first row now", "Seema completed first row")]
    [InlineData("Raj has the last column", "Raj completed ninth column")]
    public void Writes_a_standard_sentence(string said, string saved) => Assert.Equal([saved], Announcement.Read([said]).Wins);

    [Fact]
    public void Prefers_the_guess_that_names_a_prize() =>
        Assert.Equal(["Seema completed first row"], Announcement.Read(["Seema completed first road", "Seema completed first row"]).Wins);

    [Theory]
    [InlineData("Prasun completed 4 corners Seema completed first row", "Prasun completed four corners|Seema completed first row")]
    [InlineData("first row goes to Seema and full house goes to Raj", "Seema completed first row|Raj completed full house")]
    [InlineData("Seema completed first row and four corners", "Seema completed first row|Seema completed four corners")]
    public void Several_wins_in_one_announcement_are_saved_apart(string said, string saved)
    {
        var session = new TambolaSession();
        session.RecordWin([said]);
        Assert.Equal(saved.Split('|'), session.Wins);
    }

    [Theory]
    [InlineData("Seema completed", "What did Seema win? Hold Winners to say the prize, or type it.")]
    [InlineData("Seema", "What did Seema win? Hold Winners to say the prize, or type it.")]
    [InlineData("Seema completed first road", "What did Seema win? Hold Winners to say the prize, or type it.")]
    [InlineData("the winner is Seema", "What did Seema win? Hold Winners to say the prize, or type it.")]
    [InlineData("won by Seema", "What did Seema win? Hold Winners to say the prize, or type it.")]
    [InlineData("Seema completed row", "Which row did Seema complete? Hold Winners to say first, second or third, or type it.")]
    [InlineData("Seema completed the fourth row", "Which row did Seema complete? Hold Winners to say first, second or third, or type it.")]
    [InlineData("Seema won a column", "Which column did Seema complete? Hold Winners to say its number, or type it.")]
    [InlineData("she completed full house", "Who completed full house? Hold Winners to say the name, or type it.")]
    [InlineData("full house", "Who completed full house? Hold Winners to say the name, or type it.")]
    [InlineData("completed", "I need a name and a prize, so nothing was saved. Hold Winners to say both, or type them.")]
    [InlineData("hello everyone", "I need a name and a prize, so nothing was saved. Hold Winners to say both, or type them.")]
    [InlineData("we are going to have tea after this game", "I need a name and a prize, so nothing was saved. Hold Winners to say both, or type them.")]
    [InlineData("Seema first row Raj", "I need a name and a prize, so nothing was saved. Hold Winners to say both, or type them.")]
    public void Asks_for_what_is_missing_and_saves_nothing(string said, string question)
    {
        var session = new TambolaSession();
        Assert.Equal(question, session.RecordWin([said]));
        Assert.Empty(session.Wins);
        Assert.False(session.HasProgress);
    }

    [Theory]
    [InlineData("Seema completed", "first row", "Seema completed first row")]
    [InlineData("Seema completed", "the third column please", "Seema completed third column")]
    [InlineData("Seema completed", "Seema completed full house", "Seema completed full house")]
    [InlineData("Seema completed", "Raj completed full house", "Raj completed full house")]
    [InlineData("Seema completed row", "second", "Seema completed second row")]
    [InlineData("Seema completed row", "the first one", "Seema completed first row")]
    [InlineData("Seema won a column", "number 5", "Seema completed fifth column")]
    [InlineData("full house", "Raj", "Raj completed full house")]
    [InlineData("completed first row", "it was Raj", "Raj completed first row")]
    [InlineData("Seema completed", "Raj won|full house", "Raj completed full house")]
    [InlineData("Seema completed", "lucky draw|first row", "Seema completed first row")]
    [InlineData("full house", "first row|Raj", "Raj completed first row")]
    public void The_missing_part_can_follow_by_itself(string said, string then, string saved)
    {
        var session = new TambolaSession();
        foreach (var words in (string[])[said, .. then.Split('|')])
        {
            Assert.Empty(session.Wins);
            session.RecordWin([words]);
        }

        Assert.Equal([saved], session.Wins);
    }

    private static TambolaSession Old() => TambolaSession.Restore("12,5,47\nPasssoon completed\nSeema completed first row")!;

    [Fact]
    public void An_old_win_without_a_prize_is_marked_and_said_to_be_unclear()
    {
        var session = Old();
        Assert.Equal([true, false], session.Wins.Select(session.IsUnfinished));
        Assert.Equal(["Passsoon completed, but the prize isn't clear. Seema completed first row."], session.Answer("who won what")!);
    }

    [Theory]
    [InlineData("Prasun completed full house", "Prasun completed full house")]
    [InlineData("Passsoon completed full house", "Passsoon completed full house")]
    [InlineData("full house", "Passsoon completed full house")]
    public void An_old_win_can_be_corrected_in_place(string words, string expected)
    {
        var session = Old();
        Assert.Equal($"Changed. {expected}.", session.CorrectWin("Passsoon completed", words));
        Assert.Equal([expected, "Seema completed first row"], session.Wins);
    }

    [Fact]
    public void A_correction_that_is_not_clear_changes_nothing()
    {
        var session = Old();
        Assert.StartsWith("I need", session.CorrectWin("Seema completed first row", "Seema completed"));
        Assert.StartsWith("I need", session.CorrectWin("Passsoon completed", "Prasun completed"));
        Assert.StartsWith("Already saved.", session.CorrectWin("Passsoon completed", "Seema completed first row"));
        Assert.Null(session.CorrectWin("Raj completed first row", "Raj completed full house"));
        Assert.Equal(Old().Wins, session.Wins);
    }

    [Fact]
    public void Announcing_the_prize_again_replaces_the_old_win_without_one()
    {
        var session = Old();
        session.RecordWin(["Passsoon completed full house"]);
        Assert.Equal(["Seema completed first row", "Passsoon completed full house"], session.Wins);
    }

    [Fact]
    public void A_worse_guess_never_makes_up_the_missing_name()
    {
        string[] house = ["Full House", "whole house", "call house", "Paul house"];
        var session = new TambolaSession();
        Assert.Equal("Who completed full house? Hold Winners to say the name, or type it.", session.RecordWin(house));
        session.RecordWin(["Mary"]);
        session.RecordWin(["Seema completed"]);
        session.RecordWin(["second full house", "Paul second full house"]);
        Assert.Equal(["Mary completed full house", "Seema completed second full house"], session.Wins);

        Assert.StartsWith("Who completed four corners?", session.RecordWin(["very completed the four corners"]));
    }

    [Fact]
    public void A_guess_with_a_name_that_has_won_before_is_preferred()
    {
        var session = new TambolaSession();
        string[] guesses = ["Passsoon completed full house", "Prasun completed full house"];
        session.RecordWin(["Prasun completed first row"]);
        session.RecordWin(guesses);
        Assert.Equal(["Prasun completed first row", "Prasun completed full house"], session.Wins);
    }

    [Theory]
    [InlineData("Mary completed first row", "very completed first row", "Mary completed first row")]
    [InlineData("Mary completed", "very completed", "Mary completed")]
    [InlineData("full house", "full house", "whole house", "call full house")]
    [InlineData("Seema first row", "Seema first row", "Sima first row")]
    [InlineData("hello there how are you", "hello there how are you", "yellow there how are you")]
    public void The_clearest_guess_is_shown_before_saving(string shown, params string[] guesses) =>
        Assert.Equal(shown, new TambolaSession().ClearestWin(guesses));

    [Fact]
    public void The_missing_part_is_shown_as_a_whole_sentence()
    {
        var session = new TambolaSession();
        session.RecordWin(["Seema completed"]);
        Assert.Equal("Seema completed first row", session.ClearestWin(["fast", "first row"]));
        Assert.Equal("Raj completed full house", session.ClearestWin(["Raj completed full house"]));
        Assert.Equal("hello", session.ClearestWin(["hello"]));
        Assert.Empty(session.Wins);
    }

    [Fact]
    public void A_cancelled_announcement_is_forgotten()
    {
        var session = new TambolaSession();
        session.RecordWin(["Seema completed"]);
        Assert.True(session.IsWinUnfinished);
        session.ForgetUnfinishedWin();
        Assert.StartsWith("Who completed first row?", session.RecordWin(["first row"]));
        session.RecordWin(["Raj"]);
        Assert.False(session.IsWinUnfinished);
        Assert.Equal(["Raj completed first row"], session.Wins);
    }

    [Fact]
    public void The_next_number_drops_an_unfinished_announcement()
    {
        var session = new TambolaSession();
        session.RecordWin(["Seema completed"]);
        session.Run("pick-next");
        Assert.StartsWith("Who completed first row?", session.RecordWin(["first row"]));
        Assert.Empty(session.Wins);
    }

    [Fact]
    public void Saves_nothing_without_a_name_or_words()
    {
        var session = new TambolaSession();
        Assert.Equal("Who completed first row? Hold Winners to say the name, or type it.", session.RecordWin(["completed first row"]));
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
    [InlineData("the first row winner is Raj")]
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
            session.RecordWin([$"Player{i} {new string('x', 200)} completed first row"]);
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
