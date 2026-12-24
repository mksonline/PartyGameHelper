namespace PartyGameHelper.Core;

/// <summary>Finds the command that spoken words ask for.</summary>
public static class PhraseMatcher
{
    /// <summary>
    /// The whole utterance has to match a phrase. Matching part of it would let ordinary chatter
    /// such as "who is next to you" pick a number.
    /// </summary>
    public static GameCommand? Match(string words, IReadOnlyList<string> gameNames, IEnumerable<GameCommand> commands)
    {
        var heard = Normalize(words);
        return heard.Length == 0
            ? null
            : commands.FirstOrDefault(c => c.Phrases.Any(p => gameNames.Any(name => Normalize(p.Replace("{game}", name)) == heard)));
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
}
