using PartyGameHelper.Core;

namespace PartyGameHelper.Games.Tambola;

/// <summary>
/// Knows the prizes, and answers questions about the saved wins. <see cref="Announcement"/> writes those.
/// </summary>
public static class TambolaScore
{
    /// <summary>The TV doesn't accept more than 200 letters at once.</summary>
    private const int LongestPart = 200;

    /// <summary>What recognizers write for "row". Each one still needs a number.</summary>
    internal static readonly string[] Rows = ["row", "line", "raw", "roe"];

    internal static readonly string[] Columns = ["column", "columns", "colum", "coloumn"];

    private static readonly string[][] Ordinals =
    [
        ["first", "1st", "1", "one"], ["second", "2nd", "2", "two"], ["third", "3rd", "3", "three"], ["fourth", "4th", "4", "four"], ["fifth", "5th", "5", "five"],
        ["sixth", "6th", "6", "six"], ["seventh", "7th", "7", "seven"], ["eighth", "8th", "8", "eight"], ["ninth", "9th", "9", "nine"],
    ];

    /// <summary>The usual prizes, with the ways people say them and recognizers write them.</summary>
    private static readonly (string Prize, string[][] Phrases)[] Prizes =
    [
        ("four corners", Pairs(["4", "four", "for"], ["corners", "corner"])),
        ("first row", [.. Pairs(["first", "1st", "top"], Rows), .. Pairs(Rows, ["1", "one"])]),
        ("second row", [.. Pairs(["second", "2nd", "middle"], Rows), .. Pairs(Rows, ["2", "two"])]),
        ("third row", [.. Pairs(["third", "3rd", "bottom", "last"], Rows), .. Pairs(Rows, ["3", "three"])]),
        ("early five", Pairs(["early", "first", "jaldi", "quick"], ["five", "5"])),
        .. Ordinals.Select((words, i) => ($"{words[0]} column", (string[][])[.. Pairs(words[..2], Columns), .. Pairs(Columns, words[2..])])),
        ("ninth column", Pairs(["last"], Columns)),
        ("second full house", Pairs(["second", "2nd"], ["full house", "fullhouse", "housefull", "house"])),
        ("third full house", Pairs(["third", "3rd"], ["full house", "fullhouse", "housefull", "house"])),
        ("full house", [["first", "full", "house"], ["full", "house"], ["fullhouse"], ["house", "full"], ["housefull"], ["housie"]]),
    ];

    /// <summary>
    /// Prizes that some houses add, and short forms of the usual ones. They only count in an announcement, because in a
    /// question, such as "who won dinner", they may be about something else.
    /// </summary>
    private static readonly (string Prize, string[][] Phrases)[] OnlyAnnounced =
    [
        ("four corners", [.. Pairs(["all", "full"], ["corners", "corner", "four corners", "4 corners"]), ["corners"], ["corner"]]),
        .. new[]
        {
            "early seven", "lucky seven", "lucky five", "lucky star", "star", "pyramid", "temperature", "bulls eye", "bull's eye", "breakfast", "lunch", "dinner",
            "king corner", "queen corner", "king's corner", "queen's corner", "center", "centre", "odd numbers", "even numbers", "bonus prize", "consolation prize",
        }.Select(p => (p, Pairs([p], [""]))),
        ("full house", [["house"]]),
    ];

    internal static readonly HashSet<string> Winning =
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
    internal static (string Prize, int Start, int Length)? FindPrize(string[] words, bool announced = false)
    {
        for (var start = 0; start < words.Length; start++)
        {
            foreach (var (prize, phrases) in announced ? [.. OnlyAnnounced, .. Prizes] : Prizes)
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

    /// <summary>Words without the punctuation around them. Names such as O'Brien stay whole.</summary>
    internal static string[] Split(string text) => text
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        .Select(w => w.Trim(',', '.', '!', '?', ';', ':', '"', '“', '”'))
        .Where(w => w.Length > 0)
        .ToArray();

    private static string[][] Pairs(string[] first, string[] second) => [.. first.SelectMany(a => second.Select(b => $"{a} {b}".Split(' ', StringSplitOptions.RemoveEmptyEntries)))];
}
