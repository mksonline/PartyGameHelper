using System.Collections.Concurrent;

namespace PartyGameHelper.Core;

/// <summary>Finds the command that spoken words ask for.</summary>
public static class PhraseMatcher
{
    /// <summary>Words that say nothing about which command is meant. Leave "me" and "to" out: "next to me" isn't a request.</summary>
    private static readonly HashSet<string> Empty = ["the", "a", "an", "this", "that", "now", "just", "our", "my"];

    private static readonly ConcurrentDictionary<string, string> Cores = new();

    /// <summary>
    /// The whole utterance has to match a phrase. Matching part of it would let ordinary chatter
    /// such as "who is next to you" pick a number.
    /// </summary>
    public static GameCommand? Match(string words, IReadOnlyList<string> gameNames, IEnumerable<GameCommand> commands)
    {
        var heard = Core(words);
        if (heard.Length == 0)
            return null;

        var phrases = commands.SelectMany(command => command.Phrases
            .SelectMany(p => p.Contains("{game}") ? gameNames.Select(name => p.Replace("{game}", name)) : [p])
            .Select(p => (Command: command, Core: Cores.GetOrAdd(p, Core)))).ToList();
        if (phrases.Find(p => p.Core == heard).Command is { } exact)
            return exact;

        var vocabulary = phrases.SelectMany(p => p.Core.Split(' ')).ToHashSet();
        var mended = string.Join(' ', Speech.Mend(heard.Split(' '), vocabulary));
        return mended == heard ? null : phrases.Find(p => p.Core == mended).Command;
    }

    /// <summary>Lower case, without punctuation, "please" and repeated words.</summary>
    public static string Normalize(string words)
    {
        var letters = words.Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ').ToArray();
        var spoken = new string(letters)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w is not ("please" or "ok" or "okay"))
            .ToArray();

        // "Next, next!" is one impatient request, not an unknown phrase.
        return string.Join(' ', spoken.Where((w, i) => i == 0 || w != spoken[i - 1]));
    }

    private static string Core(string words) => string.Join(' ', Normalize(words).Split(' ').Where(w => !Empty.Contains(w)));
}
