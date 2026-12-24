using PartyGameHelper.Core;

namespace PartyGameHelper.Games.ScoreBoard;

/// <summary>One line of the board.</summary>
/// <param name="Scores">One for each round. Null where nobody has filled one in, which counts as 0 but looks different.</param>
/// <param name="Character">The cartoon character beside the name, as an index in <see cref="CartoonCast.Characters"/>.</param>
public sealed record Player(string Name, IReadOnlyList<int?> Scores, int Character)
{
    public const int LongestName = 20;

    public int Total => Scores.Sum() ?? 0;

    /// <summary>A tidy name that can be saved, or null when nothing is left of it.</summary>
    public static string? CleanName(string name)
    {
        // The bar separates a name from its scores in the saved text.
        var letters = name.Select(c => c == '|' || char.IsControl(c) ? ' ' : c).ToArray();
        var clean = string.Join(' ', new string(letters).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
        if (clean.Length > LongestName)
            clean = clean[..(char.IsHighSurrogate(clean[LongestName - 1]) ? LongestName - 1 : LongestName)].TrimEnd();
        return clean.Length == 0 ? null : clean;
    }
}
