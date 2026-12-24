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
        ["won", "win", "wins", "winning", "completed", "complete", "got", "claimed", "finished", "done"];

    private static readonly HashSet<string> Asking = ["who", "what", "which", "did", "has", "anyone", "anybody", "somebody", "someone"];
    private static readonly HashSet<string> Naming = ["winner", "winners", "score", "scores"];

    /// <summary>One word outside these, the prizes and the saved winners means the sentence was about something else.</summary>
    private static readonly HashSet<string> Known =
    [
        .. Winning, .. Asking, .. Naming,
        "can", "could", "would", "will", "you", "i", "want", "to", "hear", "know", "me", "us", "the", "a", "of", "s",
        "is", "are", "was", "were", "been", "have", "had", "all", "every", "everyone", "anything", "so", "far", "until", "now", "and", "in", "this",
        "tell", "say", "speak", "read", "list", "announce", "give", "show", "repeat", "out", "loud", "up", "again",
        "name", "names", "prize", "prizes", "any", "keeper", "game", "whats", "yet",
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

        var prize = FindPrize([.. words]);
        if (prize is { } found)
            words.RemoveRange(found.Start, found.Length);

        // "Did you win?" is meant for someone in the room.
        if (words.Contains("you") && !words.Any(w => w is "can" or "could" or "would" or "will"))
            return null;

        var names = words.Where(w => !Known.Contains(w)).ToArray();
        var asksWho = words.Any(Naming.Contains) || (words is ["any", ..] && words.Any(Winning.Contains)) || (words.Any(Asking.Contains) && words.Any(Winning.Contains));
        if (!asksWho && !(prize is not null && words.Contains("who")))
            return null;

        var matches = wins.Where(win =>
        {
            var said = Split(PhraseMatcher.Normalize(win));
            return names.All(said.Contains) && (prize is null || Mentions(said, prize.Value.Prize));
        }).ToArray();

        if (matches.Length > 0)
            return InParts(matches);

        return names.Length > 0 ? null
            : [prize is null ? "No winners have been saved yet." : $"Nobody has completed {prize.Value.Prize} yet."];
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
