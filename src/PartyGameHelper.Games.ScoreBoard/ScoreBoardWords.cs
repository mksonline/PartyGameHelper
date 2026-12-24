using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PartyGameHelper.Games.ScoreBoard;

/// <summary>Turns spoken sentences that carry a name or a score, such as "Prasun, round 1, 5", into changes to the board.</summary>
public static partial class ScoreBoardWords
{
    private static readonly string[] Units =
    [
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve",
        "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen",
    ];

    private static readonly string[] Tens = ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

    /// <summary>What recognizers write for a lone number. Only trusted right after "round" or a round's number.</summary>
    private static readonly Dictionary<string, int> SoundsLikeNumber = new()
    {
        ["won"] = 1, ["to"] = 2, ["too"] = 2, ["tree"] = 3, ["free"] = 3, ["for"] = 4, ["fore"] = 4, ["ate"] = 8, ["tan"] = 10,
    };

    private static readonly HashSet<string> Round = ["round", "rounds", "around", "ground"];
    private static readonly HashSet<string> Players = ["player", "players", "playa"];
    private static readonly HashSet<string> Adding = ["add", "at", "ad", "and", "had", "new"];
    private static readonly HashSet<string> Removing = ["remove", "delete", "drop"];
    private static readonly HashSet<string> Minus = ["minus", "negative"];
    private static readonly HashSet<string> Fillers =
        ["in", "score", "scores", "scored", "got", "gets", "has", "makes", "made", "point", "points"];

    /// <summary>Someone who starts like this wants to know a score, not to fill one in.</summary>
    private static readonly HashSet<string> Questions =
        ["who", "whos", "what", "whats", "which", "how", "did", "does", "do", "has", "have", "is", "are", "was", "were", "when", "why", "if", "tell", "say", "show", "check"];

    /// <summary>What can stand around a name, a round and a score in a longer sentence.</summary>
    private static readonly HashSet<string> Around =
    [
        .. Fillers, "on", "at", "for", "to", "as", "the", "a", "of", "with", "from", "is", "was", "are", "it", "that", "just", "more", "another", "s", "by", "also", "and", "off",
        "give", "add", "plus", "put", "set", "change", "update", "make", "write", "mark", "enter", "record", "correct", "fix", "note", "increase", "get", "scoring", "earned", "wins", "won",
        "subtract", "deduct", "reduce", "decrease", "take", "current",
    ];

    /// <summary>"Prasun is 5" may be about a child, so without a number of points these need one of the others.</summary>
    private static readonly HashSet<string> OnlyLinking = ["on", "at", "for", "to", "as", "the", "a", "of", "with", "from", "is", "was", "are", "it", "that", "just", "s", "by", "also", "and"];

    private static readonly HashSet<string> Raising = ["add", "give", "plus", "increase", "more", "another"];
    private static readonly HashSet<string> Lowering = ["subtract", "deduct", "reduce", "decrease"];
    private static readonly HashSet<string> Zero = ["nothing", "nil", "zilch"];

    internal static readonly string[] Ordinals = ["", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth"];

    /// <returns>What to say, or null when the sentence wasn't an order for the board.</returns>
    public static string? Act(string sentence, ScoreBoardSession board)
    {
        sentence = NewPlayer().Replace(ToTheGame().Replace(sentence, "add player ${name}"), "add player ");
        var words = Split(sentence);

        if (words.Length > 2 && Adding.Contains(words[0]) && Players.Contains(words[1]))
            return Add(sentence, board);

        // "Take Seema out" and "remove Seema from the game"
        var takesOut = words.Length > 2 && words[0] is "take" or "kick" or "throw" && words.Skip(1).Take(words.Length - 1).Any(w => w is "out" or "off");
        if (takesOut || (words.Length > 1 && Removing.Contains(words[0])))
        {
            var rest = words[1..].Where(w => w is not "the" && !(takesOut && w is "out" or "off")).ToArray();
            if (rest is [_, .., "from" or "of", "game" or "board" or "list" or "scoreboard" or "players" or "team"])
                rest = rest[..^2];
            if (rest is ["last" or "latest", var round] && Round.Contains(round))
                return board.RemoveLastRound() ?? "Round 1 has to stay.";
            if (rest is [var which, _, ..] && Round.Contains(which) && Number(rest, 1) is { } wanted && wanted.Next == rest.Length)
                return wanted.Value == board.Rounds && board.RemoveLastRound() is { } removed
                    ? removed
                    : "Only the last round can be removed.";
            if (rest.Length > 1 && Players.Contains(rest[0]))
                rest = rest[1..];
            if (FindPlayer(rest, board, wholeSentence: true) is { } leaving)
                return board.RemovePlayer(leaving.Player.Name);
            // "Take 5 off Seema" is about her score.
            if (!takesOut)
                return null;
        }

        // "Round 1, Prasun, 5" says the round first.
        var start = words is ["in", ..] ? 1 : 0;
        if (words.Length > start && Round.Contains(words[start])
            && Number(words, start + 1, soundsLike: true) is { } first && FindPlayer(words[first.Next..], board) is { } scorer)
            return Score([.. words[start..first.Next], .. words[(first.Next + scorer.Length)..]], scorer.Player, board);

        return FindPlayer(words, board) is { } found && Score(words[found.Length..], found.Player, board) is { } scored ? scored
            : ScoreInAnyOrder(words, board);
    }

    /// <summary>Lower-case words. "Prasun's" becomes "prasun", and "-5" becomes "minus 5".</summary>
    internal static string[] Split(string sentence)
    {
        var text = sentence.ToLowerInvariant().Replace('’', '\'').Replace('−', '-') + " ";
        var letters = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\'' && i + 2 < text.Length && text[i + 1] == 's' && !char.IsLetterOrDigit(text[i + 2]))
                i++;
            else if (c == '-' && i + 1 < text.Length && char.IsAsciiDigit(text[i + 1]) && (i == 0 || !char.IsLetterOrDigit(text[i - 1])))
                letters.Append(" minus ");
            else if (c != '\'')
                letters.Append(IsPartOfWord(c) ? c : ' ');
        }

        return [.. letters.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w is not ("please" or "okay" or "ok"))];
    }

    /// <summary>
    /// The player that <paramref name="words"/> starts with, and how many words the name took. An exact name wins.
    /// Otherwise a name that sounds the same will do, because recognizers spell names in their own way.
    /// </summary>
    internal static (Player Player, int Length)? FindPlayer(string[] words, ScoreBoardSession board, bool wholeSentence = false)
    {
        var lengths = Enumerable.Range(1, Math.Min(words.Length, 4)).Reverse().Where(n => !wholeSentence || n == words.Length).ToArray();
        foreach (var length in lengths)
        {
            var said = string.Concat(words[..length]);
            if (board.Players.FirstOrDefault(p => string.Concat(Split(p.Name)) == said) is { } exact)
                return (exact, length);
        }

        foreach (var length in lengths)
        {
            var said = Sound(string.Concat(words[..length]));
            var alike = board.Players.Where(p => SoundsAlike(Sound(string.Concat(Split(p.Name))), said)).Take(2).ToArray();
            if (alike.Length == 1)
                return (alike[0], length);
        }

        return null;
    }

    private static string? Add(string sentence, ScoreBoardSession board)
    {
        // From the sentence itself, because the name should keep its own spelling. "Add players Manish, Seema and Prasun" adds three.
        var names = BetweenNames().Split(sentence).Select(n => n.Trim(' ', '.', '!', '?', ':', '"'))
            .Where(n => n.Length > 0 && !n.Equals("please", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (names.Length <= 1)
            return names.Length == 0 ? null : board.AddPlayer(names[0]);

        var before = board.Players.Count;
        foreach (var name in names)
            board.AddPlayer(name);
        return board.Players.Count - before is > 0 and var added
            ? $"{(added == 1 ? "1 player is" : $"{added} players are")} in."
            : board.AddPlayer(names[^1]);
    }

    /// <summary>"Add a new player called Raj".</summary>
    [GeneratedRegex(@"^\W*(?:(?:please|okay|ok)\W+)*(?:(?:add|ad|include)\s+)?(?:(?:a|an|the|another|one|more|new)\s+)+(?:player|playa)\b(?:\s+(?:called|named|name\s+is|name))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NewPlayer();

    /// <summary>"Add Raj to the game", which has to name the game: people add salt too. "Add 3 to the game" names nobody.</summary>
    [GeneratedRegex(@"^\W*(?:(?:please|okay|ok)\W+)*(?:add|ad|include)\s+(?:(?:the\s+)?(?:new\s+)?players?\s+)?(?<name>(?!(?:minus\s+)?\d).+?)\s+(?:(?:to|in|into|on)\s+(?:(?:the|this|our)\s+)?(?:game|board|list|team|score\s*board|players)|as\s+(?:(?:a|new|another)\s+)*players?)\W*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ToTheGame();

    /// <summary>
    /// "Give Seema 7 points", "put 7 for Seema in the second round" and the like: finds the name, the round and the score
    /// wherever they are, as long as nothing else is said.
    /// </summary>
    private static string? ScoreInAnyOrder(string[] sentence, ScoreBoardSession board)
    {
        if (sentence.Length < 2 || Questions.Contains(sentence[0]))
            return null;

        var words = sentence.ToList();
        Player? player = null;
        for (var i = 0; i < words.Count && player is null; i++)
        {
            if (Around.Contains(words[i]) || Round.Contains(words[i]) || Number([.. words], i) is not null || FindPlayer([.. words.Skip(i)], board) is not { } found)
                continue;
            player = found.Player;
            words.RemoveRange(i, found.Length);
        }

        if (player is null)
            return null;

        var lowers = words.Any(Lowering.Contains) || (words[0] is "minus" or "take" && words.Any(w => w is "from" or "off"));
        var changes = lowers || words.Any(Raising.Contains);
        var round = TakeRound(words, board) ?? board.Rounds;

        int? score = null;
        for (var i = 0; i < words.Count;)
        {
            var negative = Minus.Contains(words[i]);
            if (Zero.Contains(words[i]) || (words[i] == "no" && i + 1 < words.Count && words[i + 1] is "points" or "point" or "score"))
            {
                if (score is not null)
                    return null;
                (score, i) = (0, i + 1);
            }
            else if (Number([.. words], negative ? i + 1 : i) is { } points)
            {
                if (score is not null)
                    return null;
                (score, i) = (negative ? -points.Value : points.Value, points.Next);
            }
            else if (!Around.Contains(words[i++]))
                return null;
        }

        if (score is not { } value || (sentence.Any(w => w is "is" or "was" or "are") && words.All(w => OnlyLinking.Contains(w) || Number([w], 0) is not null)
            && !sentence.Any(Round.Contains)))
            return null;
        if (round < 1 || round > board.Rounds)
            return $"There is no round {round} yet. Say next round first.";

        if (changes)
            value = (player.Scores[round - 1] ?? 0) + (lowers ? -Math.Abs(value) : value);
        return Math.Abs(value) > ScoreBoardSession.BiggestScore ? TooMany : board.SetScore(player.Name, round, value);
    }

    private const string TooMany = "That is too many for one round. The most is 9999.";

    /// <summary>Takes "round 2", "the second round", "2nd round" or "this round" out of the words.</summary>
    internal static int? TakeRound(List<string> words, ScoreBoardSession board)
    {
        for (var i = 0; i < words.Count; i++)
        {
            if (!Round.Contains(words[i]))
                continue;

            if (i > 0 && Place(words[i - 1]) is { } place)
            {
                words.RemoveRange(i - 1, 2);
                return place;
            }

            if (i > 0 && words[i - 1] is "this" or "current")
            {
                words.RemoveRange(i - 1, 2);
                return board.Rounds;
            }

            if (Number([.. words], i + 1, soundsLike: true) is not { } number)
                return null;
            words.RemoveRange(i, number.Next - i);
            return number.Value;
        }

        return null;
    }

    /// <summary>1 for "first" or "1st", and so on.</summary>
    internal static int? Place(string word) => Array.IndexOf(Ordinals, word) is >= 1 and var place ? place
        : word.Length > 2 && word[^2..] is "st" or "nd" or "rd" or "th" && int.TryParse(word[..^2], NumberStyles.None, CultureInfo.InvariantCulture, out var digits) ? digits
        : null;

    [GeneratedRegex(@"[,;]|\band\b|\b(?:\w+\s+)?(?:players?|playa)\b|\bplease\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BetweenNames();

    /// <summary>What follows the name: "round 1 5", "scored 5 in round 1", or "scored 5" for the current round.</summary>
    private static string? Score(string[] words, Player player, ScoreBoardSession board)
    {
        int? round = null, score = null;
        for (var i = 0; i < words.Length;)
        {
            if (Round.Contains(words[i]) && round is null && i + 1 < words.Length)
            {
                if (Number(words, i + 1, soundsLike: true) is not { } numbered)
                    return null;

                (round, i) = numbered;
                // "Round one two" and "round 1 for" are a round and then a score.
                if (score is null && i == words.Length - 1 && SoundsLikeNumber.TryGetValue(words[i], out var alike))
                    (score, i) = (alike, i + 1);
                continue;
            }

            if (Minus.Contains(words[i]) || Number(words, i) is not null)
            {
                var negative = Minus.Contains(words[i]);
                if (score is not null || Number(words, negative ? i + 1 : i) is not { } points)
                    return null;
                (score, i) = (negative ? -points.Value : points.Value, points.Next);
                continue;
            }

            if (!Fillers.Contains(words[i]))
                return null;
            i++;
        }

        // "Round 1, 5" is often written as "round 15".
        if (score is null && round > board.Rounds)
        {
            var digits = round.Value.ToString(CultureInfo.InvariantCulture);
            var splits = Enumerable.Range(1, digits.Length - 1)
                .Where(at => digits[at] != '0' || at == digits.Length - 1)
                .Select(at => (Round: int.Parse(digits[..at], CultureInfo.InvariantCulture), Score: int.Parse(digits[at..], CultureInfo.InvariantCulture)))
                .Where(s => s.Round <= board.Rounds).ToArray();
            if (splits.Length != 1)
                return null;
            (round, score) = splits[0];
        }

        if (score is null)
            return null;
        if (round < 1 || round > board.Rounds)
            return $"There is no round {round} yet. Say next round first.";
        if (score is < -ScoreBoardSession.BiggestScore or > ScoreBoardSession.BiggestScore)
            return TooMany;

        return board.SetScore(player.Name, round ?? board.Rounds, score.Value);
    }

    /// <summary>Reads the number at <paramref name="at"/>, whether written "25", "twenty five" or "one hundred and five".</summary>
    internal static (int Value, int Next)? Number(string[] words, int at, bool soundsLike = false)
    {
        if (at >= words.Length)
            return null;
        if (int.TryParse(words[at], NumberStyles.None, CultureInfo.InvariantCulture, out var digits))
            return at + 1 < words.Length && words[at + 1] == "hundred" && digits is > 0 and < 100 && !soundsLike ? (digits * 100, at + 2) : (digits, at + 1);
        if (soundsLike && SoundsLikeNumber.TryGetValue(words[at], out var alike))
            return (alike, at + 1);
        if (words[at] == "hundred")
            return (100, at + 1);
        if (Small(words, at) is not { } small)
            return null;

        // A round's number is followed by its score, so "round one hundred" is 100 points in round 1.
        if (soundsLike || small.Next >= words.Length || words[small.Next] != "hundred")
            return small;

        var next = small.Next + 1;
        var rest = Small(words, next < words.Length && words[next] == "and" ? next + 1 : next);
        return rest is { } more ? (small.Value * 100 + more.Value, more.Next) : (small.Value * 100, next);
    }

    private static (int Value, int Next)? Small(string[] words, int at)
    {
        if (at >= words.Length)
            return null;
        if (Array.IndexOf(Units, words[at]) is >= 0 and var unit)
            return (unit, at + 1);
        if (Array.IndexOf(Tens, words[at]) is not (>= 2 and var tens))
            return null;

        var ones = at + 1 < words.Length ? Array.IndexOf(Units, words[at + 1]) : -1;
        return ones is >= 1 and <= 9 ? (tens * 10 + ones, at + 2) : (tens * 10, at + 1);
    }

    /// <summary>One spelling for the letters that recognizers mix up in names, such as "Prasoon" and "Prasun".</summary>
    private static string Sound(string name)
    {
        var sound = name.Replace("oo", "u").Replace("ou", "u").Replace("ee", "i").Replace("ea", "i").Replace("y", "i")
            .Replace("sh", "s").Replace("ph", "f").Replace("w", "v").Replace("ck", "k").Replace("c", "k").Replace("z", "s");
        sound = string.Concat(sound.Where((c, i) => i == 0 || c != sound[i - 1]));
        return string.Concat(sound.Where((c, i) => c != 'h' || i == 0));
    }

    /// <summary>The same sound, or in a longer name one letter different after the first.</summary>
    private static bool SoundsAlike(string name, string said)
    {
        if (name == said)
            return name.Length > 1;
        if (Math.Min(name.Length, said.Length) < 5 || Math.Abs(name.Length - said.Length) > 1 || name[0] != said[0])
            return false;

        var start = name.Zip(said).TakeWhile(pair => pair.First == pair.Second).Count();
        var (a, b) = (name[start..], said[start..]);
        return a.Length == b.Length ? a[1..] == b[1..] : a.Length > b.Length ? a[1..] == b : a == b[1..];
    }

    /// <summary>Hindi and other scripts write vowels as marks, which are not letters.</summary>
    private static bool IsPartOfWord(char c) => char.IsLetterOrDigit(c)
        || char.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;
}
