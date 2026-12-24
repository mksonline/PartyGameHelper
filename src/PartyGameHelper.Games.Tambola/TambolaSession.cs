using System.Globalization;
using System.Security.Cryptography;
using PartyGameHelper.Core;

namespace PartyGameHelper.Games.Tambola;

/// <summary>Picks the numbers 1 to 90 at random, each one once.</summary>
public sealed class TambolaSession : IGameSession, IScoreKeeper
{
    public const int Highest = 90;

    public static readonly GameCommand PickNext = new("pick-next", "Pick Next",
    [
        "pick next number", "pick the next number", "pick next", "pick a number", "pick number",
        "next", "next number", "next one", "call next",
    ], Icon: "M5 4.5v15L15.5 12zM19 4.5v15");

    /// <summary>Keeps the saved text well under what the TV accepts.</summary>
    private const int MostWins = 50;

    private readonly List<int> _picked;
    private readonly List<string> _wins;

    public TambolaSession() : this([], []) { }

    private TambolaSession(List<int> picked, List<string> wins) => (_picked, _wins) = (picked, wins);

    /// <summary>Picked numbers, oldest first.</summary>
    public IReadOnlyList<int> Picked => _picked;

    public IReadOnlyList<string> Wins => _wins;

    public int? Current => _picked.Count == 0 ? null : _picked[^1];

    public bool HasProgress => _picked.Count > 0 || _wins.Count > 0;

    public bool IsOver => _picked.Count == Highest;

    public string Summary => $"{_picked.Count} of {Highest} picked";

    public IReadOnlyList<GameCommand> Commands => IsOver ? [] : [PickNext];

    public string? Run(string commandId)
    {
        if (commandId != PickNext.Id || IsOver)
            return null;

        // Drawn at the moment of asking, so a saved session never holds numbers still to come.
        var left = Enumerable.Range(1, Highest).Except(_picked).ToArray();
        var number = left[RandomNumberGenerator.GetInt32(left.Length)];
        _picked.Add(number);
        return Words(number);
    }

    public string RecordWin(IReadOnlyList<string> guesses)
    {
        if (TambolaScore.Write(guesses, out var missingName) is not { } win)
            return missingName is null ? "Nothing was heard, so nothing was saved." : $"Who completed {missingName}? Say the name too.";
        if (_wins.Contains(win))
            return $"Already saved. {win}.";
        if (_wins.Count == MostWins)
            return "The list of winners is full. Remove one first.";

        _wins.Add(win);
        return $"Saved. {win}.";
    }

    public string? RemoveWin(string win) => _wins.Remove(win) ? $"Removed. {win}." : null;

    public IReadOnlyList<string>? Answer(string question) =>
        TambolaScore.Answer(question, _wins) ?? TambolaAnswers.To(question, _picked);

    /// <summary>The picked numbers on the first line, then one win on each line.</summary>
    public string Save() => string.Join('\n', [string.Join(',', _picked), .. _wins]);

    public static TambolaSession? Restore(string state)
    {
        var lines = state.Split('\n');
        var picked = new List<int>();
        foreach (var part in lines[0].Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                || number is < 1 or > Highest
                || picked.Contains(number))
                return null;

            picked.Add(number);
        }

        return new(picked, [.. lines.Skip(1).Where(win => win.Length > 0)]);
    }

    public static string Words(int number) => $"The next number is... number {number}.";
}
