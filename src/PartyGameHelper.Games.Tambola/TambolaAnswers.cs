using System.Globalization;
using PartyGameHelper.Core;

namespace PartyGameHelper.Games.Tambola;

/// <summary>
/// Answers questions about the picked numbers, such as "say the last 4 numbers" or "was 47 picked".
/// People word these in many ways, so it looks at the words used instead of listing whole sentences.
/// </summary>
public static class TambolaAnswers
{
    /// <summary>Few enough that nobody waits long for a chance to say "stop".</summary>
    private const int NumbersInOneBreath = 10;

    private static readonly HashSet<string> Picked = ["picked", "selected", "called", "drawn", "chosen", "out", "come", "came"];
    private static readonly HashSet<string> Requests = ["say", "tell", "read", "repeat", "list", "announce", "speak", "give", "what", "which"];

    /// <summary>One word outside these (and numbers) means that the sentence was about something else.</summary>
    private static readonly HashSet<string> Known =
    [
        .. Picked, .. Requests,
        "can", "could", "would", "will", "you", "i", "want", "to", "hear", "know", "me", "us", "the", "a", "of",
        "was", "were", "is", "are", "be", "been", "has", "have", "had", "did", "that", "it", "we", "just",
        "number", "numbers", "all", "every", "last", "latest", "previous", "recent", "current", "first",
        "how", "many", "left", "remaining", "so", "far", "from", "start", "beginning", "end", "till", "until", "now",
        "again", "loud", "in", "order", "game", "not", "yet", "s",
    ];

    private static readonly string[] Units =
    [
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve",
        "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen",
    ];

    private static readonly string[] Tens = ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

    /// <returns>What to say, in parts with a short pause between them, or null when it wasn't a question for this game.</returns>
    public static IReadOnlyList<string>? To(string question, IReadOnlyList<int> picked)
    {
        var words = PhraseMatcher.Normalize(question).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (string.Join(' ', words) is "repeat" or "repeat that" or "repeat it" or "say again" or "say it again" or "say that again")
            words = ["say", "last", "number"];

        var numbers = TakeNumbers(words);
        if (words.Count == 0 || numbers.Count > 1 || !words.All(Known.Contains))
            return null;

        int? number = numbers.Count == 1 ? numbers[0] : null;
        var last = words.Any(w => w is "last" or "latest" or "previous" or "recent" or "current");
        var first = words.Contains("first");
        var saysNumber = words.Any(w => w is "number" or "numbers");
        var saysPicked = words.Any(Picked.Contains);

        if (words.Contains("many"))
            return number is null && words.Contains("numbers")
                ? [$"{picked.Count} picked, {TambolaSession.Highest - picked.Count} left."]
                : null;

        if (number is { } wanted && !last && !first)
            return saysPicked && words[0] is ("is" or "was" or "has" or "have" or "did") && wanted is >= 1 and <= TambolaSession.Highest
                ? [picked.Contains(wanted) ? $"Yes, {wanted} was picked." : $"No, {wanted} has not been picked."]
                : null;

        if (!saysNumber && !words.Any(Requests.Contains))
            return null;

        if (last || first)
            return Some(picked, number ?? 1, first);

        if (saysNumber && words.Any(w => w is "left" or "remaining" or "not"))
        {
            var left = Enumerable.Range(1, TambolaSession.Highest).Except(picked).ToArray();
            return left.Length == 0 ? NoneLeft : InParts($"{Count(left.Length)} left", left);
        }

        if (!words.Contains("all") && !words.Contains("every") && !(words.Contains("numbers") && saysPicked))
            return null;

        var backwards = words.IndexOf("end") is >= 0 and var end && words.IndexOf("start") > end;
        return picked.Count == 0 ? NonePicked
            : InParts($"{Count(picked.Count)} picked{(backwards ? ", newest first" : "")}", backwards ? picked.Reverse() : picked);
    }

    public static readonly string[] NoneLeft = [$"All {TambolaSession.Highest} numbers have been picked."];

    private static readonly string[] NonePicked = ["No numbers have been picked yet."];

    private static IReadOnlyList<string>? Some(IReadOnlyList<int> picked, int count, bool first)
    {
        if (count < 1)
            return null;
        if (picked.Count == 0)
            return NonePicked;
        if (count == 1)
            return [first ? $"The first number was {picked[0]}." : $"The last number was {picked[^1]}."];
        if (count > picked.Count)
            return InParts($"Only {Count(picked.Count)} picked", picked);

        return first
            ? InParts($"The first {count} numbers", picked.Take(count))
            : InParts($"The last {count} numbers, oldest first", picked.TakeLast(count));
    }

    private static string Count(int count) => count == 1 ? "1 number" : $"{count} numbers";

    private static string[] InParts(string opening, IEnumerable<int> numbers)
    {
        var parts = numbers.Chunk(NumbersInOneBreath).Select(some => string.Join(", ", some) + ".").ToArray();
        parts[0] = $"{opening}. {parts[0]}";
        return parts;
    }

    /// <summary>Takes the numbers out of <paramref name="words"/>, whether written "47" or "forty seven".</summary>
    private static List<int> TakeNumbers(List<string> words)
    {
        var found = new List<int>();
        for (var i = 0; i < words.Count; i++)
        {
            var length = 1;
            int value;
            if (int.TryParse(words[i], NumberStyles.None, CultureInfo.InvariantCulture, out var digits))
                value = digits;
            else if (Array.IndexOf(Tens, words[i]) is >= 2 and var tens)
            {
                var unit = i + 1 < words.Count ? Array.IndexOf(Units, words[i + 1]) : -1;
                var hasUnit = unit is >= 1 and <= 9;
                value = tens * 10 + (hasUnit ? unit : 0);
                length = hasUnit ? 2 : 1;
            }
            else if (Array.IndexOf(Units, words[i]) is >= 0 and var small)
                value = small;
            // "Last 4 numbers" is often heard as "last for numbers".
            else if (i > 0 && words[i - 1] is ("last" or "first") && words[i] is ("for" or "to" or "too"))
                value = words[i] == "for" ? 4 : 2;
            else
                continue;

            found.Add(value);
            words.RemoveRange(i, length);
            i--;
        }

        return found;
    }
}
