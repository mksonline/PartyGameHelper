using PartyGameHelper.Core;

namespace PartyGameHelper.Games.Tambola;

/// <summary>
/// What was understood of the words that announce a win. A win needs both who won and which prize, so with one of them
/// missing there is nothing to save yet, and <see cref="Question"/> asks for it.
/// </summary>
/// <param name="Wins">One standard sentence for each win, such as "Seema completed first row".</param>
/// <param name="Name">Who won, when the prize is missing.</param>
/// <param name="Prize">The prize, when the name is missing.</param>
/// <param name="Kind">"row" or "column", when it wasn't said which one.</param>
public sealed record Announcement(IReadOnlyList<string> Wins, string? Name = null, string? Prize = null, string? Kind = null)
{
    private const string Between = " completed ";
    private const int LongestName = 60;
    private const int MostWordsInName = 6;

    /// <summary>Words around the name. Taken off both ends of it.</summary>
    private static readonly HashSet<string> Joining =
    [
        "completed", "complete", "completes", "won", "wins", "win", "one", "got", "gets", "get", "finished", "finishes",
        "claimed", "claims", "claim", "did", "done", "made", "makes", "takes", "took", "goes", "went", "has", "have", "had", "is", "was", "are", "were",
        "just", "also", "the", "a", "all", "his", "her", "their", "by", "to", "for", "of", "and", "winner", "winners", "prize", "ticket",
        "in", "on", "this", "game", "now", "today", "yes", "yeah", "ok", "okay", "so", "please", "that", "its", "it's", "hey", "tambola", "um", "uh", "oh", "wow",
        "it", "congratulations", "congrats", "again", "here", "with", "announce", "record", "save", "write", "add",
    ];

    /// <summary>With one of these in it, it isn't a name but some other sentence.</summary>
    private static readonly HashSet<string> NotNames =
    [
        "he", "she", "it", "they", "we", "you", "i", "me", "my", "your", "this", "that", "these", "those", "who", "what", "which", "where", "when", "why", "how",
        "someone", "somebody", "anyone", "anybody", "nobody", "everyone", "everybody", "nothing", "something", "not", "no", "number", "numbers", "next",
        "row", "rows", "line", "lines", "raw", "roe", "column", "columns", "corner", "corners", "house", "prize", "prizes", "winner", "winners",
        "very", "whole", "call", "full", "all", "hello", "hi", "thanks", "thank", "can", "will", "do", "does", "think", "said", "say", "is", "are", "was", "were", "has", "have", "the",
    ];

    private static readonly Announcement Unclear = new([]);

    /// <summary>What to ask for, or null when both parts are known.</summary>
    public string? Question => this switch
    {
        { Wins.Count: > 0 } => null,
        { Name: { } name, Kind: "row" } => $"Which row did {name} complete? Hold Winners to say first, second or third, or type it.",
        { Name: { } name, Kind: { } kind } => $"Which {kind} did {name} complete? Hold Winners to say its number, or type it.",
        { Name: { } name } => $"What did {name} win? Hold Winners to say the prize, or type it.",
        { Prize: { } prize } => $"Who completed {prize}? Hold Winners to say the name, or type it.",
        _ => "I need a name and a prize, so nothing was saved. Hold Winners to say both, or type them.",
    };

    /// <summary>Reads what was said, using the first guess that has a name and a prize, unless the best guess has no name.</summary>
    /// <param name="known">The names in the saved wins. A guess with one of these is more likely right than a new spelling.</param>
    /// <param name="before">What was understood the last time, when a part was missing. The words can be just that part.</param>
    public static Announcement Read(IReadOnlyList<string> guesses, Announcement? before = null, IReadOnlyCollection<string>? known = null)
    {
        var read = guesses.Select(g => (Words: TambolaScore.Split(g), Read: Read(TambolaScore.Split(g)))).ToArray();
        var complete = read.Select(r => r.Read).Where(r => r.Wins.Count > 0).ToArray();
        // When the best guess is only a prize, the others are other spellings of it: "whole house" for "full house". Their
        // names are made up. "Very completed first row" does have a name, only misheard, so there another guess can have it right.
        var noName = read.FirstOrDefault(r => r.Read != Unclear) is { Read.Prize: not null, Words: var best } && IsOnlyPrize(best);
        if (complete.Length > 0 && !noName)
            return complete.FirstOrDefault(r => known is not null && r.Wins.All(w => known.Contains(NameOf(w)))) ?? complete[0];

        if (before is not null)
        {
            foreach (var (words, now) in read)
            {
                var prize = now.Prize ?? (before.Kind is null ? null : Numbered(words, before.Kind)) ?? (before.Name is null ? before.Prize : null);
                // An unknown prize looks like a name, so the name that was asked about stays.
                var name = before.Name ?? now.Name;
                if (name is not null && prize is not null)
                    return new([Write(name, prize)]);
            }
        }

        var first = read.Select(r => r.Read).FirstOrDefault(r => r != Unclear) ?? Unclear;
        return before is null || first.Prize is not null || first.Kind is not null || (first.Name is not null && read.Any(r => r.Words.Any(Wins))) ? first : before;

        static bool Wins(string word) => TambolaScore.Winning.Contains(word.ToLowerInvariant());
    }

    /// <summary>
    /// The guess to show for checking before it is saved: the one that <see cref="Read(IReadOnlyList{string}, Announcement?, IReadOnlyCollection{string}?)"/>
    /// understands. When it is just the missing part of <paramref name="before"/>, the whole sentence.
    /// </summary>
    public static string Clearest(IReadOnlyList<string> guesses, Announcement? before = null, IReadOnlyCollection<string>? known = null)
    {
        var read = Read(guesses, before, known);
        if (read == before)
            return guesses[0];
        return guesses.FirstOrDefault(g => Read(TambolaScore.Split(g)) is var one && one.Wins.SequenceEqual(read.Wins)
                && (one.Name, one.Prize, one.Kind) == (read.Name, read.Prize, read.Kind))
            ?? (read.Wins is [var win] ? win : guesses[0]);
    }

    private static bool IsOnlyPrize(string[] words) =>
        TambolaScore.FindPrize(words, announced: true) is { } found
        && NameIn(words[..found.Start]).Length == 0 && NameIn(words[(found.Start + found.Length)..]).Length == 0;

    /// <summary>The name in a sentence that <see cref="Write"/> made.</summary>
    public static string NameOf(string win) => win.LastIndexOf(Between, StringComparison.Ordinal) is > 0 and var at ? win[..at] : win;

    private static Announcement Read(string[] words)
    {
        var prizes = new List<string>();
        var names = new List<string>();
        var rest = words;
        while (TambolaScore.FindPrize(rest, announced: true) is { } found)
        {
            names.Add(NameIn(rest[..found.Start]));
            prizes.Add(found.Prize);
            rest = rest[(found.Start + found.Length)..];
        }

        names.Add(NameIn(rest));
        if (prizes.Count == 0)
            return Partial(words);
        if (names.All(n => n.Length == 0))
            return prizes.Count == 1 ? new([], Prize: prizes[0]) : Unclear;

        // The names come before the prizes, or after them. On both sides of one prize, it isn't clear whose it is.
        var ahead = names[0].Length > 0;
        if (ahead ? names[^1].Length > 0 : names.Skip(1).Any(n => n.Length == 0))
            return Unclear;

        var wins = new List<string>();
        for (var i = 0; i < prizes.Count; i++)
        {
            // "Seema completed first row and four corners" names Seema once.
            if (ahead && names[i].Length == 0)
                names[i] = names[i - 1];
            var name = names[ahead ? i : i + 1];
            if (!IsName(name))
                return prizes.Count == 1 ? new([], Prize: prizes[0]) : Unclear;
            wins.Add(Write(name, prizes[i]));
        }

        return new(wins);
    }

    /// <summary>No prize was named. Finds the winner at least, and whether it was a row or a column.</summary>
    private static Announcement Partial(string[] words)
    {
        var kindAt = Array.FindIndex(words, w => TambolaScore.Rows.Contains(w.ToLowerInvariant()) || TambolaScore.Columns.Contains(w.ToLowerInvariant()));
        var kind = kindAt < 0 ? null : TambolaScore.Rows.Contains(words[kindAt].ToLowerInvariant()) ? "row" : "column";
        var verbAt = Array.FindIndex(words, w => TambolaScore.Winning.Contains(w.ToLowerInvariant()));
        var name = NameIn(verbAt >= 0 ? words[..verbAt] : kindAt >= 0 ? words[..kindAt] : words);
        if (name.Length == 0 && verbAt >= 0)
            name = NameIn(words[(verbAt + 1)..]);

        // Without a word such as "completed", only one or two words are likely to be a name.
        return IsName(name) && (verbAt >= 0 || name.Split(' ').Length <= 2) ? new([], name, Kind: kind) : Unclear;
    }

    private static string? Numbered(string[] words, string kind) => words
        .Select(w => TambolaScore.FindPrize([w, kind]) ?? TambolaScore.FindPrize([kind, w]))
        .FirstOrDefault(f => f is not null)?.Prize;

    private static bool IsName(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length is > 0 and <= MostWordsInName && name.Any(char.IsLetter)
            && !words.Any(w => NotNames.Contains(w.ToLowerInvariant()) || TambolaScore.Winning.Contains(w.ToLowerInvariant()));
    }

    private static string NameIn(string[] words)
    {
        bool Joins(string word) => Joining.Contains(word.ToLowerInvariant());
        var name = words.SkipWhile(Joins).Reverse().SkipWhile(Joins).Reverse().ToArray();
        // "Raj's got the full house" is about Raj.
        if (name.Length > 0 && (name[^1].EndsWith("'s") || name[^1].EndsWith("’s")) && name[^1].Length > 2)
            name[^1] = name[^1][..^2];
        return string.Join(' ', name.Select(w => w.Equals("and", StringComparison.OrdinalIgnoreCase) ? "and" : char.ToUpperInvariant(w[0]) + w[1..]));
    }

    private static string Write(string name, string prize) => $"{(name.Length <= LongestName ? name : name[..LongestName].TrimEnd())}{Between}{prize}";
}
