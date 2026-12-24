using PartyGameHelper.Games.Tambola;

namespace PartyGameHelper.Tests;

public class TambolaSessionTests
{
    [Fact]
    public void Picks_every_number_from_1_to_90_exactly_once()
    {
        var session = new TambolaSession();
        for (var i = 0; i < 90; i++)
        {
            Assert.False(session.IsOver);
            Assert.NotNull(session.Run("pick-next"));
        }

        Assert.Equal(Enumerable.Range(1, 90), session.Picked.Order());
        Assert.True(session.IsOver);
        Assert.Empty(session.Commands);
        Assert.Null(session.Run("pick-next"));
        Assert.Equal(90, session.Picked.Count);
    }

    [Fact]
    public void First_pick_is_spread_evenly_over_the_90_numbers()
    {
        const int rounds = 45_000;
        var counts = new int[91];
        for (var i = 0; i < rounds; i++)
        {
            var session = new TambolaSession();
            session.Run("pick-next");
            counts[session.Current!.Value]++;
        }

        // Chi-squared, 89 degrees of freedom. A fair picker goes above 170 less than once in a million runs.
        const double expected = rounds / 90.0;
        Assert.True(counts.Skip(1).Sum(c => (c - expected) * (c - expected) / expected) < 170);
    }

    [Fact]
    public void Restores_the_same_numbers_in_the_same_order()
    {
        var session = new TambolaSession();
        for (var i = 0; i < 25; i++)
            session.Run("pick-next");

        var restored = TambolaSession.Restore(session.Save());

        Assert.Equal(session.Picked, restored!.Picked);
        Assert.Equal(session.Current, restored.Current);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("91")]
    [InlineData("5,5")]
    [InlineData("5,x")]
    [InlineData("-3")]
    [InlineData("<b>1</b>")]
    public void Refuses_a_damaged_saved_session(string state) => Assert.Null(TambolaSession.Restore(state));

    [Theory]
    [InlineData(7, "Only number 7")]
    [InlineData(15, "1 and 5. 15")]
    [InlineData(50, "5 and 0. 50")]
    public void Speaks_the_digits_then_the_number(int number, string words) =>
        Assert.Equal(words, TambolaSession.Words(number));
}
