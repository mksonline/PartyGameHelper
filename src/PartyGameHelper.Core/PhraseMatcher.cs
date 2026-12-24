namespace PartyGameHelper.Core;

/// <summary>Finds the command that spoken words ask for.</summary>
public static class PhraseMatcher
{
    /// <summary>
    /// The whole utterance has to match a phrase. Matching part of it would let ordinary chatter
    /// such as "who is next to you" pick a number.
    /// </summary>
    public static GameCommand? Match(string words, string gameName, IEnumerable<GameCommand> commands)
    {
        var heard = Normalize(words);
        return heard.Length == 0
            ? null
            : commands.FirstOrDefault(c => c.Phrases.Any(p => Normalize(p.Replace("{game}", gameName)) == heard));
    }

    private static string Normalize(string words)
    {
        var letters = words.Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ').ToArray();
        return string.Join(' ', new string(letters)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w != "please"));
    }
}
