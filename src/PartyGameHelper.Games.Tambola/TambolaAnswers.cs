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

    /// <summary>How many numbers "the last numbers" are, when nobody says how many.</summary>
    private const int UsualCount = 5;

    private static readonly HashSet<string> Picked =
        ["picked", "selected", "called", "drawn", "chosen", "announced", "out", "come", "came", "gone", "done", "over", "taken", "marked"];

    /// <summary>These only ask something after "did", "have" and the like. "Pick 47" isn't a question.</summary>
    private static readonly HashSet<string> Picking = ["pick", "select", "call", "draw", "choose", "announce", "get", "say"];

    private static readonly HashSet<string> Requests =
        ["say", "tell", "read", "repeat", "list", "announce", "speak", "give", "show", "hear", "know", "remind", "go", "what", "whats", "which", "recall", "rewind", "recite", "run"];

    private static readonly HashSet<string> Checks =
        ["is", "was", "were", "has", "have", "had", "did", "do", "does", "if", "whether", "check", "are"];

    /// <summary>One word outside these (and numbers) means that the sentence was about something else.</summary>
    private static readonly HashSet<string> Known =
    [
        .. Picked, .. Picking, .. Requests, .. Checks,
        "can", "could", "would", "will", "you", "i", "want", "to", "me", "us", "the", "a", "of", "for", "on", "with", "and", "or", "any",
        "be", "been", "that", "this", "these", "those", "them", "it", "we", "just", "there", "one", "ones", "were",
        "number", "numbers", "all", "every", "everything", "whole", "entire", "complete", "last", "latest", "previous", "recent", "recently", "current", "currently", "first", "most",
        "how", "many", "much", "more", "left", "remaining", "remain", "remains", "pending", "balance", "so", "far", "from", "start", "beginning", "end", "till", "until", "upto", "up", "now",
        "everyone", "everybody", "our", "ve", "count", "still", "full", "list", "they", "came", "haven", "hasn", "t", "recap",
        "again", "loud", "aloud", "in", "order", "game", "board", "not", "yet", "already", "s", "back", "before", "through", "time", "once", "history",
    ];

    /// <summary>Other words that people use for the same thing here.</summary>
    private static readonly Dictionary<string, string> Same = new()
    {
        ["digit"] = "number", ["digits"] = "numbers", ["figure"] = "number", ["figures"] = "numbers", ["nos"] = "numbers", ["num"] = "number", ["nums"] = "numbers",
        ["ball"] = "number", ["balls"] = "numbers", ["coin"] = "number", ["coins"] = "numbers", ["picks"] = "numbers", ["calls"] = "numbers",
        ["past"] = "last", ["final"] = "last", ["havent"] = "not", ["hasnt"] = "not", ["couple"] = "2", ["preceding"] = "previous", ["earlier"] = "previous",
    };

    /// <summary>Ways to ask for the last number that don't name it.</summary>
    private static readonly GameCommand Again = new("again", "",
    [
        "come again", "pardon", "pardon me", "i beg your pardon", "what was it", "what was that", "what did you say", "what did it say",
        .. Speech.Phrases("repeat|say|read|tell_me|tell it|that|number|this|last_one|- again|once_more|one_more_time|-").Where(p => p.Split(' ').Any(w => w is not ("say" or "read" or "tell" or "me" or "that" or "this" or "it"))),
        "one more time", "once more", "once again", "what did you call", "what did you pick", "what did it call", "what did it pick",
        .. Speech.Phrases("i|we didn_t|couldn_t|did_not|could_not|missed hear|catch|get|- that|it|number|that_number|the_last_one|that_one").Where(p => p.Contains("missed") != (p.Contains("hear") || p.Contains("catch") || p.Contains("get"))),
    ]);

    private static readonly string[] Ordinals =
        ["", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth"];

    private static readonly string[] Units =
    [
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve",
        "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen",
    ];

    private static readonly string[] Tens = ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

    private static readonly HashSet<string> Vocabulary = [.. Known, .. Same.Keys, .. Units, .. Tens.Where(t => t.Length > 0), .. Ordinals.Skip(1)];

    /// <returns>What to say, in parts with a short pause between them, or null when it wasn't a question for this game.</returns>
    public static IReadOnlyList<string>? To(string question, IReadOnlyList<int> picked)
    {
        var words = Speech.Mend(PhraseMatcher.Normalize(question).Split(' ', StringSplitOptions.RemoveEmptyEntries), Vocabulary)
            .Select(w => Same.GetValueOrDefault(w, w)).ToList();
        if (PhraseMatcher.Match(question, [], [Again]) is not null)
            words = ["say", "last", "number"];

        // In "the one before this one", one isn't a number.
        for (var i = words.Count - 1; i > 0; i--)
        {
            if (words[i] is ("one" or "ones") && words[i - 1] is ("this" or "that" or "the" or "last" or "which" or "current" or "previous" or "latest"))
                words[i] = words[i] == "one" ? "number" : "numbers";
        }

        if (words is ["what", "was" or "is", "before", "that" or "this" or "it"])
            words = ["say", "number", "before"];
        // "Which ones haven't come" asks for the numbers that are left.
        if (words.Remove("haven") | words.Remove("hasn"))
        {
            words.RemoveAll(w => w is "t");
            words.AddRange(["not", "number"]);
        }
        if (words.Contains("recap"))
            words.AddRange(["all", "numbers"]);

        var place = TakeOrdinal(words);
        var numbers = TakeNumbers(words);
        if (words.Count == 0 || numbers.Count > 1 || (place is not null && numbers.Count > 0) || !words.All(Known.Contains))
            return null;

        int? number = numbers.Count == 1 ? numbers[0] : null;
        bool Has(params string[] any) => words.Any(any.Contains);
        var saysNumber = Has("number", "numbers");
        var saysPicked = words.Any(Picked.Contains) || (Has("did", "have", "has") && words.Any(Picking.Contains));
        var asks = words.Any(Requests.Contains);
        var last = Has("last", "latest", "recent", "recently", "current", "currently");
        var first = Has("first");
        var open = Has("left", "remaining", "remain", "remains", "pending", "balance", "not");

        if (Has("many", "much", "count"))
            return number is null && place is null && !last && !first && (saysNumber || open || saysPicked || Has("go"))
                ? [$"{picked.Count} picked, {TambolaSession.Highest - picked.Count} left."]
                : null;

        if (place is { } nth)
            return saysNumber || saysPicked ? At(picked, nth, fromEnd: last) : null;

        // "The five numbers before" are the last five, and so are "five numbers that came out just now".
        if (number is not null && ((Has("numbers") && Has("before", "just")) || Has("rewind")))
            last = true;

        // "The previous number" is the one before the one that everybody sees. "The previous 5 numbers" are the last 5.
        if (number is null && (Has("before") || (Has("previous") && !Has("numbers"))))
            return saysNumber ? At(picked, 2, fromEnd: true) : null;
        last |= Has("previous") || (number is not null && Has("back") && Has("go"));

        if (number is { } wanted && !last && !first)
        {
            if (wanted is < 1 or > TambolaSession.Highest)
                return null;
            if (open && Has("left", "remaining", "pending") && words[0] is "is")
                return [picked.Contains(wanted) ? $"No, {wanted} was picked." : $"Yes, {wanted} is still left."];
            return ((saysPicked && Has("or") && Has("not")) || (saysPicked || (Has("there") && words[0] is "is" or "was")) && words.Any(Checks.Contains)) || Has("check")
                ? [picked.Contains(wanted) ? $"Yes, {wanted} was picked." : $"No, {wanted} has not been picked."]
                : null;
        }

        // "It was the last one" tells something.
        if ((!saysNumber && !asks && number is null) || (words[0] is ("it" or "that" or "this") && !asks))
            return null;

        // "Start from the first number and read all"
        if ((last || first) && !(first && number is null && Has("all", "every")))
            return Some(picked, number ?? (Has("numbers") ? Math.Clamp(picked.Count, 1, UsualCount) : 1), first);

        if (open && (saysNumber || words is ["what", ..] or ["whats", ..]))
        {
            var left = Enumerable.Range(1, TambolaSession.Highest).Except(picked).ToArray();
            return left.Length == 0 ? NoneLeft : InParts($"{Count(left.Length)} left", left);
        }

        if (Has("all", "every", "everything", "whole", "entire", "complete", "history", "full") ? saysNumber || saysPicked || Has("say", "tell", "read", "list", "repeat", "show", "history")
            : (Has("numbers") && (saysPicked || asks)) || (Has("far") && saysPicked && words[0] is "what" or "which"))
        {
            var backwards = words.IndexOf("end") is >= 0 and var end && words.IndexOf("start") > end;
            return picked.Count == 0 ? NonePicked
                : InParts($"{Count(picked.Count)} picked{(backwards ? ", newest first" : "")}", backwards ? picked.Reverse() : picked);
        }

        return saysNumber && asks && !Has("go") ? Some(picked, 1, first: false) : null;
    }

    /// <summary>The third number, or the third last.</summary>
    private static IReadOnlyList<string> At(IReadOnlyList<int> picked, int place, bool fromEnd) =>
        picked.Count == 0 ? NonePicked
        : place > picked.Count ? [$"Only {Count(picked.Count)} picked so far."]
        : !fromEnd ? [$"Number {place} to be picked was {picked[place - 1]}."]
        : place == 2 ? [$"The number before {picked[^1]} was {picked[^2]}."]
        : [$"Number {place} from the end was {picked[^place]}."];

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

    /// <summary>Takes out "third", "3rd" or "12th". "First" stays, because "the first 3 numbers" needs it.</summary>
    private static int? TakeOrdinal(List<string> words)
    {
        for (var i = 0; i < words.Count; i++)
        {
            var place = Array.IndexOf(Ordinals, words[i]);
            if (place < 2 && words[i].Length > 2 && words[i][^2..] is ("st" or "nd" or "rd" or "th"))
                place = int.TryParse(words[i][..^2], NumberStyles.None, CultureInfo.InvariantCulture, out var digits) ? digits : place;
            if (place == 1)
                words[i] = "first";
            if (place < 2)
                continue;

            words.RemoveAt(i);
            return place;
        }

        return null;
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
