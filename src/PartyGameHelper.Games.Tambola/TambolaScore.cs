using PartyGameHelper.Core;

namespace PartyGameHelper.Games.Tambola;

/// <summary>
/// Turns what the host announced into one standard sentence per win, such as "Seema completed first row",
/// and answers questions about those sentences.
/// </summary>
public static class TambolaScore
{
    private const int LongestSentence = 120;

    /// <summary>The TV doesn't accept more than 200 letters at once.</summary>
    private const int LongestPart = 200;

    /// <summary>The usual prizes, with the ways people say them and recognizers write them.</summary>
    private static readonly (string Prize, string[][] Phrases)[] Prizes =
    [
        ("four corners", Pairs(["4", "four", "for"], ["corners", "corner"])),
        ("first row", Pairs(["first", "1st", "top"], ["row", "line", "raw", "roe"])),
        ("second row", Pairs(["second", "2nd", "middle"], ["row", "line", "raw", "roe"])),
        ("third row", Pairs(["third", "3rd", "bottom", "last"], ["row", "line", "raw", "roe"])),
        ("early five", Pairs(["early", "first", "jaldi", "quick"], ["five", "5"])),
        ("second full house", Pairs(["second", "2nd"], ["full house", "fullhouse", "housefull", "house"])),
        ("full house", [["first", "full", "house"], ["full", "house"], ["fullhouse"], ["house", "full"], ["housefull"], ["housie"]]),
    ];

    /// <summary>Words between the name and the prize. Taken off both ends of the name.</summary>
    private static readonly HashSet<string> Joining =
    [
        "completed", "complete", "completes", "won", "wins", "win", "one", "got", "gets", "get", "finished", "finishes",
        "claimed", "claims", "claim", "did", "done", "made", "makes", "takes", "took", "goes", "went", "has", "have", "had", "is", "was",
        "just", "also", "the", "a", "all", "his", "her", "their", "by", "to", "for", "of", "and", "winner", "prize", "ticket",
    ];

    private static readonly HashSet<string> Winning =
        ["won", "win", "wins", "winning", "completed", "complete", "got", "claimed", "finished", "done", "took", "taken", "gone", "bagged"];

    /// <summary>Said about much else too, so these only count next to a prize or the word "prize".</summary>
    private static readonly HashSet<string> Taking = ["got", "finished", "done", "took", "taken", "gone", "bagged"];

    private static readonly HashSet<string> Asking = ["who", "what", "which", "did", "has", "anyone", "anybody", "somebody", "someone", "many"];
    private static readonly HashSet<string> Naming = ["winner", "winners", "score", "scores", "results", "champion", "champions"];

    /// <summary>What recognizers write for "winner" and "winners".</summary>
    private static readonly Dictionary<string, string> Misheard = new()
    {
        ["winer"] = "winner", ["winers"] = "winners", ["winner's"] = "winners", ["winner’s"] = "winners", ["vinner"] = "winner", ["vinners"] = "winners",
    };

    private static readonly HashSet<string> Latest = ["last", "latest", "recent"];

    /// <summary>One word outside these, the prizes and the saved winners means the sentence was about something else.</summary>
    private static readonly HashSet<string> Known =
    [
        .. Winning, .. Taking, .. Asking, .. Naming, .. Latest,
        "can", "could", "would", "will", "you", "i", "want", "to", "hear", "know", "me", "us", "the", "a", "of", "s",
        "is", "are", "was", "were", "been", "have", "had", "all", "every", "everyone", "anything", "so", "far", "until", "now", "and", "in", "this",
        "tell", "say", "speak", "read", "list", "announce", "give", "show", "repeat", "out", "loud", "up", "again",
        "name", "names", "prize", "prizes", "any", "keeper", "game", "whats", "yet",
        "we", "our", "do", "let", "for", "with", "about", "there", "be", "how", "people", "players", "else", "till", "date", "today", "tonight", "currently", "body",
        "declare", "call", "shout", "recite", "reveal", "remind", "present", "announcement", "announcements", "lucky", "session", "round", "recorded", "saved", "most", "first",
    ];

    /// <summary>Writes the win as a standard sentence, using the first guess that names a usual prize.</summary>
    /// <param name="missingName">The prize, when one was heard without a winner.</param>
    /// <returns>The sentence, or null when there is nothing to save.</returns>
    public static string? Write(IReadOnlyList<string> guesses, out string? missingName)
    {
        missingName = null;
        foreach (var guess in guesses)
        {
            var words = Split(guess);
            if (FindPrize(words) is not { } found)
                continue;

            var before = Name(words[..found.Start]);
            var after = Name(words[(found.Start + found.Length)..]);
            if (before.Length == 0 && after.Length == 0)
                missingName ??= found.Prize;
            // With words on both sides, more than one win was announced, so keep them all as they were said.
            else if (before.Length == 0 || after.Length == 0)
            {
                missingName = null;
                return Shorten($"{before}{after} completed {found.Prize}");
            }
        }

        // House prizes, such as "Raj won the lucky star", are kept in the words that were used.
        return missingName is null && guesses.Select(g => string.Join(' ', Split(g))).FirstOrDefault(g => g.Length > 0) is { } said
            ? Shorten(Capital(said))
            : null;
    }

    /// <summary>True for a question such as "who won", which must not be saved as a win.</summary>
    public static bool IsQuestion(string words) => Answer(words, []) is not null;

    /// <returns>What to say, in parts with a short pause between them, or null when it wasn't a question about winners.</returns>
    public static IReadOnlyList<string>? Answer(string question, IReadOnlyList<string> wins)
    {
        var words = Split(PhraseMatcher.Normalize(question)).ToList();
        for (var i = 1; i < words.Count; i++)
        {
            // "Who won" is often heard as "who one".
            if (words[i] == "one" && words[i - 1] == "who")
                words[i] = "won";
        }

        words = [.. words.Select(w => Misheard.GetValueOrDefault(w, w))];

        var prize = FindPrize([.. words]);
        if (prize is { } found)
            words.RemoveRange(found.Start, found.Length);

        // "Did you win?" is meant for someone in the room.
        if (words.Contains("you") && !words.Any(w => w is "can" or "could" or "would" or "will" or "know"))
            return null;

        // "We have a winner!" tells something. It doesn't ask.
        if ((words is ["what", "a", ..] || words is ["we" or "i" or "you" or "he" or "she" or "they" or "everyone" or "everybody" or "this", "have" or "are" or "am" or "is" or "got", ..])
            && !words.Any(w => w is "any" or "who" or "which") && !(words[0] != "what" && words.Contains("what")))
            return null;

        var names = words.Where(w => !Known.Contains(w)).ToArray();
        var aboutPrizes = prize is not null || words.Any(w => w is "prize" or "prizes");
        var asks = words.Any(Asking.Contains) || words is ["any" or "is" or "are" or "was" or "were" or "have", ..];
        var asksWho = words.Any(Naming.Contains)
            || (asks && words.Any(w => Taking.Contains(w) ? aboutPrizes : Winning.Contains(w)))
            || (prize is not null && words.Contains("who"));
        if (!asksWho)
            return null;

        // One odd word can't change what "winners" asks for, unless it says whose, as in "the winners of the match", or who,
        // as in "the winners are Raj".
        if (names is [var odd] && words.Contains("winners") && words is not [.., "are" or "is", _] && !words.Any(w => w is "of" or "in" or "at" or "from")
            && !wins.Any(win => Split(PhraseMatcher.Normalize(win)).Contains(odd)))
            names = [];

        var matches = wins.Where(win =>
        {
            var said = Split(PhraseMatcher.Normalize(win));
            return names.All(said.Contains) && (prize is null || Mentions(said, prize.Value.Prize));
        }).ToArray();

        if (matches.Length > 0 && prize is null && names.Length == 0)
        {
            if (words.Any(Latest.Contains))
                return InParts([matches[^1]]);
            if (words.Contains("first"))
                return InParts([matches[0]]);
            if (words.Contains("many"))
                return InParts([$"{matches.Length} {(matches.Length == 1 ? "win" : "wins")} so far", .. matches]);
        }

        if (matches.Length > 0)
            return InParts(matches);

        return names.Length > 0 ? null
            : [prize is null ? "Eh! No winners recorded yet." : $"Nobody has completed {prize.Value.Prize} yet."];
    }

    private static List<string> InParts(IEnumerable<string> wins)
    {
        var parts = new List<string>();
        foreach (var win in wins)
        {
            if (parts.Count > 0 && parts[^1].Length + win.Length + 2 <= LongestPart)
                parts[^1] += $" {win}.";
            else
                parts.Add($"{win}.");
        }

        return parts;
    }

    private static bool Mentions(string[] words, string prize)
    {
        while (FindPrize(words) is { } found)
        {
            if (found.Prize == prize)
                return true;
            words = words[(found.Start + found.Length)..];
        }

        return false;
    }

    /// <summary>The prize that is mentioned first.</summary>
    private static (string Prize, int Start, int Length)? FindPrize(string[] words)
    {
        for (var start = 0; start < words.Length; start++)
        {
            foreach (var (prize, phrases) in Prizes)
            {
                foreach (var phrase in phrases)
                {
                    if (words.Skip(start).Take(phrase.Length).SequenceEqual(phrase, StringComparer.OrdinalIgnoreCase))
                        return (prize, start, phrase.Length);
                }
            }
        }

        return null;
    }

    private static string Name(string[] words)
    {
        bool Joins(string word) => Joining.Contains(word.ToLowerInvariant());
        var name = words.SkipWhile(Joins).Reverse().SkipWhile(Joins).Reverse().ToArray();
        // "Raj's got the full house" is about Raj.
        if (name.Length > 0 && (name[^1].EndsWith("'s") || name[^1].EndsWith("’s")) && name[^1].Length > 2)
            name[^1] = name[^1][..^2];
        return string.Join(' ', name.Select(w => w.Equals("and", StringComparison.OrdinalIgnoreCase) ? "and" : Capital(w)));
    }

    /// <summary>Words without the punctuation around them. Names such as O'Brien stay whole.</summary>
    private static string[] Split(string text) => text
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        .Select(w => w.Trim(',', '.', '!', '?', ';', ':', '"', '“', '”'))
        .Where(w => w.Length > 0)
        .ToArray();

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];

    private static string Shorten(string text) => text.Length <= LongestSentence ? text : text[..LongestSentence].TrimEnd();

    private static string[][] Pairs(string[] first, string[] second) => [.. first.SelectMany(a => second.Select(b => new[] { a }.Concat(b.Split(' ')).ToArray()))];
}
