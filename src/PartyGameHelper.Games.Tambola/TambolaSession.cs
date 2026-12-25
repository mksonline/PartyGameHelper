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
        .. Speech.Phrases("pick|select|choose|draw|call|generate|- next|another|new|random|one_more|next_random|one|- number|digit").Where(p => p is not ("number" or "digit") and not ("one number" or "one digit")),
        .. Speech.Phrases("pick|select|choose|draw|call|read out|- next|next_one|next_number"), .. Speech.Phrases("pick|draw another|another_one|one_more"),
        .. Speech.Phrases("give|give_me|give_us|get|get_me|show|show_me|show_us|tell|tell_me|tell_us|say|announce|have|see|bring|roll|go_to|move_to|what_is|what_s|whats next|another|new|random|one_more number|digit|one").Where(p => !p.EndsWith("another one") && !p.EndsWith("new one") && !p.EndsWith("more one") && !p.EndsWith("random one")),
        "give me a number", "give us a number", "tell me a number", "go next", "next number is", "what comes next", "what is next", "what s next", "continue",
        "ready for the next one", "ready for the next number", "ready for next", "ready for next number", "we are ready for the next one", "we are ready for the next number", "we re ready for the next one", "we re ready for the next number",
    ], Icon: "M5 4.5v15L15.5 12zM19 4.5v15");

    /// <summary>Keeps the saved text well under what the TV accepts.</summary>
    private const int MostWins = 50;

    /// <summary>One pick in this many gets a funny word. More would slow the game down.</summary>
    private const int PicksPerJoke = 5;

    private readonly List<int> _picked;
    private readonly List<string> _wins;
    private Moment? _moment;

    /// <summary>The last announcement, while its name or prize is still missing. The next number drops it.</summary>
    private Announcement? _unfinished;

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
        _unfinished = null;
        _moment = new(IsOver ? MomentKind.Finale
            : _picked.Count % PicksPerJoke != 0 ? MomentKind.Tick
            : _picked.Count % (2 * PicksPerJoke) == 0 ? MomentKind.Good
            : MomentKind.SoSo);
        return Words(number);
    }

    public Moment? TakeMoment()
    {
        var moment = _moment;
        _moment = null;
        return moment;
    }

    public string RecordWin(IReadOnlyList<string> guesses)
    {
        if (guesses.Count > 0 && Speech.Readings(guesses[0], ["Tambola"]).FirstOrDefault(TambolaScore.IsQuestion) is { } question)
            return TambolaScore.Answer(question, _wins) is [var all] ? all : "Nothing was saved. Tap Winners to hear them all.";
        if (!guesses.Any(g => g.Any(char.IsLetterOrDigit)))
            return "I didn't hear a winner. Keep holding the button while you speak, then let go.";

        var read = Announcement.Read(guesses, _unfinished, KnownNames);
        if (read.Question is { } missing)
        {
            _unfinished = read;
            return missing;
        }

        _unfinished = null;
        var wins = read.Wins.Except(_wins).ToArray();
        if (wins.Length == 0)
            return $"Already saved. {string.Join(". ", read.Wins)}.";
        if (_wins.Count + wins.Length > MostWins)
            return "The list of winners is full. Remove one first.";

        // "Raj completed", from before a prize was needed, is now known to be about this win.
        foreach (var name in wins.Select(Announcement.NameOf))
        {
            if (_wins.FindIndex(w => IsUnfinished(w) && Announcement.Read([w]).Name == name) is >= 0 and var old)
                _wins.RemoveAt(old);
        }

        _wins.AddRange(wins);
        _moment = new(MomentKind.BigWin);
        return $"Saved. {string.Join(". ", wins)}.";
    }

    private string[] KnownNames => [.. _wins.Where(w => !IsUnfinished(w)).Select(Announcement.NameOf)];

    public string ClearestWin(IReadOnlyList<string> guesses) => Announcement.Clearest(guesses, _unfinished, KnownNames);

    public bool IsWinUnfinished => _unfinished is not null;

    public void ForgetUnfinishedWin() => _unfinished = null;

    public bool IsUnfinished(string win) => Announcement.Read([win]).Question is not null;

    public string? CorrectWin(string win, string words)
    {
        var at = _wins.IndexOf(win);
        if (at < 0)
            return null;

        var read = Announcement.Read([words], IsUnfinished(win) ? Announcement.Read([win]) : null);
        if (read.Question is not null)
            return "I need a name and a prize, so nothing was changed.";
        var others = _wins.Where((_, i) => i != at);
        if (read.Wins.All(w => others.Contains(w)))
            return $"Already saved. {string.Join(". ", read.Wins)}.";

        _wins.RemoveAt(at);
        _wins.InsertRange(at, read.Wins.Except(_wins));
        return $"Changed. {string.Join(". ", read.Wins)}.";
    }

    public string? RemoveWin(string win)
    {
        if (!_wins.Remove(win))
            return null;

        _moment = new(MomentKind.Oops);
        return $"Removed. {win}.";
    }

    public IReadOnlyList<string>? Answer(string question)
    {
        // The command itself can't run any more, and silence would seem like a fault.
        if (IsOver && PhraseMatcher.Match(question, [], [PickNext]) is not null)
            return TambolaAnswers.NoneLeft;

        if (TambolaScore.Answer(question, [.. _wins.Select(w => IsUnfinished(w) ? $"{w}, but the prize isn't clear" : w)]) is not { } winners)
            return TambolaAnswers.To(question, _picked);

        if (_wins.Count > 0)
            _moment = new(MomentKind.Suspense);
        return winners;
    }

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

    public static string Words(int number) => $"Ok! The next number is {number}.";
}
