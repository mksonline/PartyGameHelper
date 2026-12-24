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
        ["in", "score", "scores", "scored", "got", "gets", "has", "had", "makes", "made", "point", "points"];

    /// <summary>Someone who starts like this wants to know a score, not to fill one in.</summary>
    private static readonly HashSet<string> Questions =
        ["who", "whos", "what", "whats", "which", "how", "did", "does", "do", "has", "have", "is", "are", "was", "were", "when", "why", "if", "tell", "say", "show", "check"];

    /// <summary>What can stand around a name, a round and a score in a longer sentence.</summary>
    private static readonly HashSet<string> Around =
    [
        .. Fillers, "on", "at", "for", "to", "as", "the", "a", "of", "with", "from", "is", "was", "are", "it", "that", "just", "more", "another", "s", "by", "also", "and", "off",
        "give", "add", "plus", "put", "set", "change", "update", "make", "write", "mark", "enter", "record", "correct", "fix", "note", "increase", "get", "scoring", "earned", "wins", "won",
        "subtract", "deduct", "reduce", "decrease", "take", "current", "away", "loses", "lost", "down", "log", "should", "be", "bonus",
    ];

    /// <summary>"Prasun is 5" may be about a child, so without a number of points these need one of the others.</summary>
    private static readonly HashSet<string> OnlyLinking = ["on", "at", "for", "to", "as", "the", "a", "of", "with", "from", "is", "was", "are", "it", "that", "just", "s", "by", "also", "and", "should", "be"];

    private static readonly HashSet<string> Raising = ["add", "give", "plus", "increase", "more", "another", "bonus"];
    private static readonly HashSet<string> Lowering = ["subtract", "deduct", "reduce", "decrease", "loses", "lost"];
    private static readonly HashSet<string> Zero = ["nothing", "nil", "zilch"];

    internal static readonly string[] Ordinals = ["", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth"];

    /// <returns>What to say, or null when the sentence wasn't an order for the board.</returns>
    public static string? Act(string sentence, ScoreBoardSession board)
    {
        if (JustAName().Match(sentence) is { Success: true } named)
            return board.AddPlayer(named.Groups["name"].Value);
        if (Joining().Match(sentence) is { Success: true } joins && !joins.Groups["name"].Value.Split(' ').Any(w => NotAName.Contains(w.ToLowerInvariant())))
            return board.AddPlayer(joins.Groups["name"].Value);

        if (LetPlay().Match(sentence) is { Success: true } lets && !NotAName.Contains(lets.Groups["name"].Value.ToLowerInvariant()))
            return board.AddPlayer(lets.Groups["name"].Value);
        if (SeveralNames().IsMatch(sentence))
            return Add(sentence[(sentence.IndexOf(' ') + 1)..], board);
        if (Renaming().Match(sentence) is { Success: true } renames && FindPlayer(Split(renames.Groups["old"].Value), board, wholeSentence: true) is { } misnamed)
            return board.RenamePlayer(misnamed.Player.Name, renames.Groups["name"].Value);

        sentence = NewPlayer().Replace(ToTheGame().Replace(sentence, "add player ${name}"), "add player ");
        var words = Split(sentence);

        if (words.Length > 2 && Adding.Contains(words[0]) && Players.Contains(words[1]))
            return Add(sentence, board);

        if (words is ["get", "rid", "of", _, ..])
            words = ["remove", .. words[3..]];
        if (Leaving().Match(string.Join(' ', words)) is { Success: true } goes && FindPlayer(goes.Groups["name"].Value.Split(' '), board, wholeSentence: true) is { } gone)
            return board.RemovePlayer(gone.Player.Name);

        // "Start round 3" is the next one when round 2 is the last.
        var start = words.SkipWhile(w => w is "start" or "begin" or "on" or "to" or "now" or "go" or "move").ToArray();
        if (start.Length > 1 && Round.Contains(start[0]) && Number(start, 1) is { } next && next.Next == start.Length && next.Value == board.Rounds + 1)
            return board.Run(ScoreBoardSession.NextRound.Id);

        // "Take Seema out" and "remove Seema from the game"
        var takesOut = words.Length > 2 && words[0] is "take" or "kick" or "throw" && words.Skip(1).Take(words.Length - 1).Any(w => w is "out" or "off");
        if (takesOut || (words.Length > 1 && (Removing.Contains(words[0]) || (words[0] == "cancel" && Round.Contains(words[^1])))))
        {
            var rest = words[1..].Where(w => w is not "the" && !(takesOut && w is "out" or "off")).ToArray();
            if (takesOut && rest is [_, .., "game" or "board" or "list" or "team"])
                rest = rest[..^1];
            if (rest is [_, .., "from" or "of", "game" or "board" or "list" or "scoreboard" or "players" or "team"])
                rest = rest[..^2];
            if (rest is ["last" or "latest" or "this" or "current", var round] && Round.Contains(round))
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
        var from = words is ["in", ..] ? 1 : 0;
        if (words.Length > from && Round.Contains(words[from])
            && Number(words, from + 1, soundsLike: true) is { } first && FindPlayer(words[first.Next..], board) is { } scorer
            && Score([.. words[from..first.Next], .. words[(first.Next + scorer.Length)..]], scorer.Player, board) is { } filled)
            return filled;

        return FindPlayer(words, board) is { } found && Score(words[found.Length..], found.Player, board) is { } scored ? scored
            : ScoreInAnyOrder(words, board) ?? SameForMany(words, board) ?? ManyScores(words, board);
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

        // The same sound first. Otherwise the 6 of "Prasoon 6" could pass for one wrong letter in a longer name.
        foreach (var alike in new Func<string, string, bool>[] { (name, said) => name == said && name.Length > 1, SoundsAlike, SameConsonants })
        {
            foreach (var length in lengths)
            {
                if (length > 1 && words[1..length].Any(w => Number([w], 0) is not null))
                    continue;

                var said = Sound(string.Concat(words[..length]));
                var those = board.Players.Where(p => alike(Sound(string.Concat(Split(p.Name))), said)).Take(2).ToArray();
                if (those.Length == 1)
                    return (those[0], length);
            }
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

    /// <summary>"Raj is joining" is about a player. "She is joining" and "my brother wants to play" don't say a name.</summary>
    private static readonly HashSet<string> NotAName =
        ["i", "he", "she", "it", "they", "we", "you", "who", "whos", "this", "that", "the", "a", "my", "your", "our", "his", "her", "their", "everyone", "everybody", "nobody", "somebody", "someone", "anyone", "anybody", "one", "no", "if", "when", "maybe", "and"];

    [GeneratedRegex(@"^\W*(?<name>[^\W\d]+(?: (?!is\b|also\b)[^\W\d]+)?)\s+(?:(?:is|also|too)\s+)*(?:joining|playing\s+too|joins|also\s+playing|will\s+(?:also\s+)?(?:play|join)|wants\s+to\s+(?:play|join))(?:\s+(?:us|too|as\s+well|in|the\s+game|now))*\W*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Joining();

    /// <summary>"Can Raj join" and "let Raj play".</summary>
    [GeneratedRegex(@"^\W*(?i:let|can|could|may)\s+(?<name>\p{Lu}[\p{L}\p{M}'’-]+)\s+(?i:play|join|join\s+in)(?i:\s+(?:us|too|as\s+well|the\s+game|now|please))*\W*$", RegexOptions.CultureInvariant)]
    private static partial Regex LetPlay();

    /// <summary>"Add Raj, Asha and Ben".</summary>
    [GeneratedRegex(@"^(?i:add|include)\s+(?!(?i:players?|playa|round|new)\b)\p{Lu}[\p{L}\p{M}'’-]+(?:(?:\s*,\s*(?:and\s+)?|\s+and\s+)\p{Lu}[\p{L}\p{M}'’-]+)+\W*$", RegexOptions.CultureInvariant)]
    private static partial Regex SeveralNames();

    /// <summary>"Rename Seema to Sima", "change Seema's name to Sima" and "Seema's name is Sima".</summary>
    [GeneratedRegex(@"^\W*(?:rename\s+(?:player\s+)?(?<old>.+?)\s+(?:to|as)|(?:change|correct|fix)\s+(?:the\s+)?name\s+of\s+(?<old>.+?)\s+to|(?:change|correct|fix)\s+(?<old>.+?)['’]?s?\s+name\s+to|(?<old>.+?)['’]?s\s+name\s+(?:is|should\s+be))\s+(?<name>(?!not\b|a\b|the\b)[^\W\d][\w'’-]*(?:\s+[^\W\d][\w'’-]*)?)\W*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Renaming();

    /// <summary>"Add Raj". Recognizers write names with a capital, and "add salt" without one.</summary>
    [GeneratedRegex(@"^\W*(?:(?i:(?:please|okay|ok)\W+)*(?i:add|include)\s+(?<name>(?!(?i:players?|playa|round|new)\b)\p{Lu}[\p{L}\p{M}'’-]+(?: \p{Lu}[\p{L}\p{M}'’-]+)?)(?i:\s+too|\s+also)?|(?i:(?:please|okay|ok)\W+)*(?i:put)\s+(?<name>\p{Lu}[\p{L}\p{M}'’-]+)\s+(?i:in))\W*(?i:please)?\W*$(?<!(?i:round|players?|score|scores|points?)\W*)", RegexOptions.CultureInvariant)]
    private static partial Regex JustAName();

    [GeneratedRegex(@"^(?<name>.+?) (?:(?:is|has|s) )*(?:leaving|has left|has quit|quits?|out of the game|left the game|left the board|leaves the game|quit the game|not playing any ?more|no longer playing|(?:doesnt|does not|dont) want to play(?: any ?more)?)(?: the game| now)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Leaving();

    /// <summary>"Add a new player called Raj".</summary>
    [GeneratedRegex(@"^\W*(?:(?:please|okay|ok)\W+)*(?:(?:add|ad|include|(?:we\s+)?have|we\s+have\s+got|we['’]ve\s+got|there\s+is|there['’]s)\s+)?(?:(?:a|an|the|another|one|more|new)\s+)+(?:player|playa)\b(?:\s+(?:called|named|name\s+is|name))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NewPlayer();

    /// <summary>"Add Raj to the game", which has to name the game: people add salt too. "Add 3 to the game" names nobody.</summary>
    [GeneratedRegex(@"^\W*(?:(?:please|okay|ok)\W+)*(?:add|ad|include)\s+(?:(?:the\s+)?(?:new\s+)?players?\s+)?(?<name>(?!(?:minus\s+)?\d).+?)\s+(?:(?:to|in|into|on)\s+(?:(?:the|this|our)\s+)?(?:game|board|list|team|score\s*board|players)|as\s+(?:(?:a|new|another)\s+)*players?)\W*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ToTheGame();

    /// <summary>
    /// "Give Seema 7 points", "put 7 for Seema in the second round" and the like: finds the name, the round and the score
    /// wherever they are, as long as nothing else is said.
    /// </summary>
    private static string? ScoreInAnyOrder(string[] sentence, ScoreBoardSession board) => Entry(sentence, board) is not { } entry ? null
        : Problem(entry, board) ?? board.SetScore(entry.Player.Name, entry.Round, entry.Score);

    /// <summary>"Everyone gets 5" and "Seema and Prasun got 5 each". One undo takes them all back.</summary>
    private static string? SameForMany(string[] sentence, ScoreBoardSession board)
    {
        if (Questions.Contains(sentence[0]))
            return null;

        var words = sentence.ToList();
        var those = new List<Player>();
        if (words.RemoveAll(w => w is "everyone" or "everybody") > 0 || (words is ["all", ..] or [.., "all"] or [.., "all", _] && words.RemoveAll(w => w is "all" || Players.Contains(w)) > 1))
        {
            those.AddRange(board.Players);
            words.RemoveAll(w => w is "each" or "else");
        }
        else if (words.RemoveAll(w => w is "each" or "both") > 0)
        {
            for (var i = 0; i < words.Count;)
            {
                if (FindName(words, i, board) is not { } found)
                    i++;
                else
                {
                    those.Add(found.Player);
                    words.RemoveRange(i, found.Length);
                }
            }
        }

        if (those.Count < (those.Count == board.Players.Count ? 1 : 2) || those.Distinct().Count() < those.Count)
            return null;

        var entries = new List<(Player Player, int Round, int Score)>();
        foreach (var player in those)
        {
            if (Entry([.. Split(player.Name), .. words], board) is not { } entry || entry.Player != player)
                return null;
            entries.Add(entry);
        }

        return entries.Select(e => Problem(e, board)).FirstOrDefault(p => p is not null) ?? board.SetScores(entries[0].Round, [.. entries.Select(e => (e.Player, e.Score))]);
    }

    /// <summary>"Prasun 5, Seema 6 and Manish 7", with or without a round. It fills in all of them or none.</summary>
    private static string? ManyScores(string[] sentence, ScoreBoardSession board)
    {
        if (sentence.Length < 4 || Questions.Contains(sentence[0]))
            return null;

        var words = sentence.ToList();
        var round = TakeRound(words, board) ?? board.Rounds;
        var names = new List<(int At, int End)>();
        for (var i = 0; i < words.Count; i++)
        {
            if (FindName(words, i, board) is not { } found)
                continue;
            names.Add((i, i + found.Length));
            i += found.Length - 1;
        }

        if (names.Count < 2)
            return null;

        // In "5 for Prasun, 6 for Seema" every part ends with the name instead of starting with it.
        var scoreFirst = Enumerable.Range(0, names[0].At).Any(i => Number([.. words], i) is not null || Zero.Contains(words[i]));
        var entries = new List<(Player Player, int Round, int Score)>();
        for (var i = 0; i < names.Count; i++)
        {
            var from = scoreFirst ? (i == 0 ? 0 : names[i - 1].End) : (i == 0 ? 0 : names[i].At);
            var to = scoreFirst ? (i == names.Count - 1 ? words.Count : names[i].End) : (i == names.Count - 1 ? words.Count : names[i + 1].At);
            if (Entry([.. words[from..to], "round", $"{round}"], board) is not { } entry || entries.Any(e => e.Player == entry.Player))
                return null;
            entries.Add(entry);
        }

        // "Prasun is 40 and Seema is 38" may be about their age.
        if (sentence.Any(w => w is "is" or "are" or "was") && sentence.All(w => OnlyLinking.Contains(w) || Number([w], 0) is not null || FindPlayer([w], board) is not null))
            return null;

        return entries.Select(e => Problem(e, board)).FirstOrDefault(p => p is not null) ?? board.SetScores(round, [.. entries.Select(e => (e.Player, e.Score))]);
    }

    private static (Player Player, int Length)? FindName(List<string> words, int at, ScoreBoardSession board) =>
        Around.Contains(words[at]) || Round.Contains(words[at]) || Number([.. words], at) is not null ? null : FindPlayer([.. words.Skip(at)], board);

    private static string? Problem((Player Player, int Round, int Score) entry, ScoreBoardSession board) =>
        entry.Round < 1 || entry.Round > board.Rounds ? $"There is no round {entry.Round} yet. Say next round first."
        : Math.Abs(entry.Score) > ScoreBoardSession.BiggestScore ? TooMany : null;

    private static (Player Player, int Round, int Score)? Entry(string[] sentence, ScoreBoardSession board)
    {
        if (sentence.Length < 2 || Questions.Contains(sentence[0]))
            return null;

        var words = sentence.ToList();
        for (var i = 0; i + 1 < words.Count; i++)
        {
            if (words[i] == "this" && words[i + 1] == "time")
                words.RemoveRange(i, 2);
        }

        Player? player = null;
        for (var i = 0; i < words.Count && player is null; i++)
        {
            if (FindName(words, i, board) is not { } found)
                continue;
            player = found.Player;
            words.RemoveRange(i, found.Length);
        }

        if (player is null || words.Count == 0)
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

        if (score is not { } value || (sentence.Any(w => w is "is" or "was" or "are" or "be") && words.All(w => OnlyLinking.Contains(w) || Number([w], 0) is not null)
            && !sentence.Any(Round.Contains)))
            return null;

        if (changes && round >= 1 && round <= board.Rounds)
            value = (player.Scores[round - 1] ?? 0) + (lowers ? -Math.Abs(value) : value);
        return (player, round, value);
    }

    private const string TooMany = "That is too many for one round. The most is 9999.";

    /// <summary>Takes "round 2", "the second round", "2nd round" or "this round" out of the words.</summary>
    internal static int? TakeRound(List<string> words, ScoreBoardSession board, bool orLast = false)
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

            if (i > 0 && words[i - 1] is "this" or "current" && !(i + 1 < words.Count && words[i + 1] == "time"))
            {
                words.RemoveRange(i - 1, 2);
                return board.Rounds;
            }

            if (Number([.. words], i + 1, soundsLike: true) is not { } number)
            {
                if (!orLast || i == 0 || words[i - 1] is not ("last" or "latest" or "previous"))
                    return null;
                // The last round is the latest one with a score in it, because a new one may just have been started.
                var before = words[i - 1] == "previous";
                words.RemoveRange(i - 1, 2);
                return before ? Math.Max(1, board.Rounds - 1)
                    : Enumerable.Range(1, board.Rounds).LastOrDefault(r => board.Players.Any(p => p.Scores[r - 1] is not null), board.Rounds);
            }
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

    /// <summary>"Prasun" is often heard as "person". Only for names with enough consonants to tell them apart.</summary>
    private static bool SameConsonants(string name, string said)
    {
        static string Consonants(string sound) => string.Concat(sound.Where(c => !"aeiou".Contains(c)));
        return Consonants(name) is { Length: > 3 } consonants && name[0] == said[0] && consonants == Consonants(said);
    }

    /// <summary>Hindi and other scripts write vowels as marks, which are not letters.</summary>
    private static bool IsPartOfWord(char c) => char.IsLetterOrDigit(c)
        || char.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;
}
