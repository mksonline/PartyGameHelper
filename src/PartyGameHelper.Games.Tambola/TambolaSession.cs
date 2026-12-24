using System.Globalization;
using System.Security.Cryptography;
using PartyGameHelper.Core;

namespace PartyGameHelper.Games.Tambola;

/// <summary>Picks the numbers 1 to 90 at random, each one once.</summary>
public sealed class TambolaSession : IGameSession
{
    public const int Highest = 90;

    public static readonly GameCommand PickNext = new("pick-next", "Pick next",
    [
        "pick next number", "pick the next number", "pick next", "pick a number", "pick number",
        "next", "next number", "next one", "call next",
    ]);

    private readonly List<int> _picked;

    public TambolaSession() => _picked = [];

    private TambolaSession(List<int> picked) => _picked = picked;

    /// <summary>Picked numbers, oldest first.</summary>
    public IReadOnlyList<int> Picked => _picked;

    public int? Current => _picked.Count == 0 ? null : _picked[^1];

    public bool HasProgress => _picked.Count > 0;

    public bool IsOver => _picked.Count == Highest;

    public string Summary => $"{_picked.Count} of {Highest} picked";

    public IReadOnlyList<GameCommand> Commands => IsOver ? [] : [PickNext];

    public string? Run(string commandId)
    {
        if (commandId != PickNext.Id || IsOver)
            return null;

        // Drawn at the moment of asking, so a saved session never holds numbers still to come.
        var left = Enumerable.Range(1, Highest).Except(_picked).ToArray();
        var number = left[RandomNumberGenerator.GetInt32(left.Length)];
        _picked.Add(number);
        return Words(number);
    }

    public string Save() => string.Join(',', _picked);

    public static TambolaSession? Restore(string state)
    {
        var picked = new List<int>();
        foreach (var part in state.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                || number is < 1 or > Highest
                || picked.Contains(number))
                return null;

            picked.Add(number);
        }

        return new(picked);
    }

    /// <summary>Says the digits first, so that 15 and 50 are not mixed up across a noisy room.</summary>
    public static string Words(int number) =>
        number < 10 ? $"Only number {number}" : $"{number / 10} and {number % 10}. {number}";
}
