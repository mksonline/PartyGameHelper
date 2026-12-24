using PartyGameHelper.Games.Tambola;

namespace PartyGameHelper.Tests;

public class TambolaAnswersTests
{
    private static readonly int[] Picked = [12, 5, 47, 90, 33, 8];

    [Theory]
    [InlineData("what was the last number selected", "The last number was 8.")]
    [InlineData("Repeat the last number, please", "The last number was 8.")]
    [InlineData("say again", "The last number was 8.")]
    [InlineData("Can you, tell me all numbers selected from start to end", "6 numbers picked. 12, 5, 47, 90, 33, 8.")]
    [InlineData("Say all numbers", "6 numbers picked. 12, 5, 47, 90, 33, 8.")]
    [InlineData("tell me all the numbers from end to start", "6 numbers picked, newest first. 8, 33, 90, 47, 5, 12.")]
    [InlineData("which numbers have been called so far", "6 numbers picked. 12, 5, 47, 90, 33, 8.")]
    [InlineData("Say last 4 Numbers", "The last 4 numbers, oldest first. 47, 90, 33, 8.")]
    [InlineData("say last four numbers", "The last 4 numbers, oldest first. 47, 90, 33, 8.")]
    [InlineData("say last for numbers", "The last 4 numbers, oldest first. 47, 90, 33, 8.")]
    [InlineData("what were the last two numbers", "The last 2 numbers, oldest first. 33, 8.")]
    [InlineData("say the last twenty five numbers", "Only 6 numbers picked. 12, 5, 47, 90, 33, 8.")]
    [InlineData("tell me the first 2 numbers", "The first 2 numbers. 12, 5.")]
    [InlineData("how many numbers are left", "6 picked, 84 left.")]
    [InlineData("what's the last number", "The last number was 8.")]
    [InlineData("which number was picked last", "The last number was 8.")]
    [InlineData("what is the current number", "The last number was 8.")]
    [InlineData("how many numbers have been picked", "6 picked, 84 left.")]
    [InlineData("was 47 picked", "Yes, 47 was picked.")]
    [InlineData("has number forty eight been called", "No, 48 has not been picked.")]
    public void Answers(string question, string answer) => Assert.Equal([answer], TambolaAnswers.To(question, Picked)!);

    [Theory]
    [InlineData("")]
    [InlineData("what is your number")]
    [InlineData("who has the last number")]
    [InlineData("was dinner called")]
    [InlineData("tell me")]
    [InlineData("say last 0 numbers")]
    [InlineData("I want all of it")]
    [InlineData("47")]
    public void Leaves_other_talk_alone(string words) => Assert.Null(TambolaAnswers.To(words, Picked));

    [Theory]
    [InlineData("which numbers are left")]
    [InlineData("say all the remaining numbers")]
    [InlineData("tell me the numbers not picked yet")]
    [InlineData("which numbers have not been called")]
    public void Reads_the_numbers_that_are_left(string question)
    {
        int[] picked = [.. Enumerable.Range(1, 87)];
        Assert.Equal(["3 numbers left. 88, 89, 90."], TambolaAnswers.To(question, picked)!);
        Assert.Equal(["All 90 numbers have been picked."], TambolaAnswers.To(question, [.. Enumerable.Range(1, 90)])!);
    }

    [Fact]
    public void Says_so_when_asked_for_a_number_after_the_last_one()
    {
        var session = new TambolaSession();
        Assert.Null(session.Answer("next please"));
        while (!session.IsOver)
            session.Run("pick-next");
        Assert.Equal(["All 90 numbers have been picked."], session.Answer("next please")!);
    }

    [Fact]
    public void Says_so_when_nothing_is_picked() =>
        Assert.Equal(["No numbers have been picked yet."], TambolaAnswers.To("say all numbers", [])!);

    [Fact]
    public void Reads_ninety_numbers_in_parts_and_misses_none()
    {
        var all = Enumerable.Range(1, 90).Reverse().ToArray();
        var parts = TambolaAnswers.To("say all numbers", all)!;
        Assert.Equal(9, parts.Count);
        Assert.All(parts, p => Assert.True(p.Length <= 200));
        Assert.Equal(string.Join(", ", all), string.Join(", ", parts.Select(p => p.Replace("90 numbers picked. ", "").TrimEnd('.'))));
    }
}
