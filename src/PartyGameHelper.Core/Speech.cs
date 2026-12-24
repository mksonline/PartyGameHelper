using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace PartyGameHelper.Core;

/// <summary>
/// What every game needs to understand people who each word things in their own way: the politeness around a request,
/// the name of the app or game in front of it, and the usual mistakes of recognizers.
/// </summary>
public static partial class Speech
{
    /// <summary>Said before a request without changing it. "Can you", "I want to" and "I didn't hear" lead to the same answer.</summary>
    [GeneratedRegex(@"^[\s,.!?:;]*(?:hey|hi|hello|ok|okay|alright|all right|so|um+|uh+|er|oh|well|now|and|then|please|kindly|sorry|excuse me|listen|just|quickly
        |(?:can|could|would|will)\s+you|(?:can|could|may)\s+(?:i|we)|(?:i|we)\s+(?:want|need|would\s+like)(?:\s+you)?(?:\s+to)?|(?:i|we)['’]d\s+like(?:\s+you)?(?:\s+to)?|i\s+wanna
        |let['’]?s|let\s+us|go\s+ahead\s+and|(?:i|we)\s+(?:missed|forgot)|(?:i|we)\s+(?:didn['’]?t|did\s+not|couldn['’]?t|could\s+not)\s+(?:hear|catch|get))(?![\w'’-])[\s,.!?:;]*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Opening();

    /// <summary>"I didn't hear the next number" asks to hear something again. It must never do anything.</summary>
    public static bool SaysMissed(string sentence) => Missed().IsMatch(sentence);

    [GeneratedRegex(@"\b(?:i|we)\s+(?:missed|forgot|(?:didn['’]?t|did\s+not|couldn['’]?t|could\s+not)\s+(?:hear|catch|get))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Missed();

    [GeneratedRegex(@"[\s,.!?:;]+(?:please|now|right\s+now|thanks|thank\s+you(?:\s+(?:very|so)\s+much)?|for\s+(?:me|us|everyone|everybody)|quickly|okay|ok|if\s+you\s+can|once\s+more)[\s,.!?:;]*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Closing();

    [GeneratedRegex(@"^([^\W\d]+)(\d+)$", RegexOptions.CultureInvariant)]
    private static partial Regex WordStuckToNumber();

    /// <summary>What recognizers write for words that games use a lot. Only trusted inside a longer sentence.</summary>
    private static readonly Dictionary<string, string> Misheard = new()
    {
        ["nest"] = "next", ["necks"] = "next", ["neck"] = "next", ["text"] = "next", ["nexts"] = "next",
        ["lost"] = "last", ["loss"] = "last", ["lasts"] = "last", ["pic"] = "pick", ["peak"] = "pick", ["peek"] = "pick", ["pig"] = "pick",
        ["exist"] = "exit", ["exits"] = "exit", ["around"] = "round", ["ground"] = "round", ["rounds"] = "round",
    };

    private static readonly HashSet<string> Yes = ["yes", "yeah", "yep", "yup", "yah", "ya", "sure", "course", "definitely", "absolutely", "confirm", "ahead"];
    private static readonly HashSet<string> No = ["no", "nope", "nah", "not", "never", "don", "dont", "cancel", "keep"];

    /// <summary>Words that may stand beside a yes or a no. Any other word means that the sentence was about something else.</summary>
    private static readonly HashSet<string> BesideYesOrNo =
    [
        "i", "m", "am", "do", "it", "go", "want", "to", "the", "this", "that", "a", "of", "s", "t", "let", "lets", "we", "really", "thanks", "thank", "you",
        "now", "yet", "game", "session", "exit", "quit", "leave", "close", "reset", "start", "new", "one", "playing", "play", "going", "on", "right", "just",
        "our", "my", "wait", "for", "me", "us", "tambola",
    ];

    /// <summary>
    /// The sentence as it was said, then without the politeness, then without the game's name in front or at the end.
    /// Try them in this order. The words keep their spelling, because they may hold a person's name.
    /// </summary>
    public static IReadOnlyList<string> Readings(string sentence, IEnumerable<string> gameNames)
    {
        var plain = Trim(sentence);
        var readings = new List<string> { sentence, plain };
        // The longest name first, so that "the score board" goes as a whole.
        foreach (var name in gameNames.OrderByDescending(n => n.Length))
        {
            if (plain.Length > name.Length && plain.StartsWith(name, StringComparison.OrdinalIgnoreCase) && !char.IsLetterOrDigit(plain[name.Length]))
                plain = Trim(plain[name.Length..]);
            if (plain.Length > name.Length && plain.EndsWith(name, StringComparison.OrdinalIgnoreCase) && !char.IsLetterOrDigit(plain[^(name.Length + 1)]))
                readings.Add(plain = Trim(plain[..^name.Length]));
        }

        readings.Add(plain);
        if (Once(plain) is { } once)
            readings.Add(once);
        return [.. readings.Where(r => r.Any(char.IsLetterOrDigit)).Distinct()];
    }

    /// <summary>"Seema 5, Seema 5" is said twice to be sure, and means it once.</summary>
    private static string? Once(string sentence)
    {
        var words = sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var plain = words.Select(w => w.Trim(',', '.', '!', '?', ';').ToLowerInvariant()).ToArray();
        for (var length = 2; length <= words.Length / 2; length++)
        {
            if (words.Length % length == 0 && plain.Where((w, i) => w != plain[i % length]).FirstOrDefault() is null)
                return Trim(string.Join(' ', words[..length]));
        }

        return null;
    }

    private static string Trim(string sentence)
    {
        // Until nothing changes, because people pile these up: "okay, um, can you please".
        for (var before = ""; before != sentence;)
        {
            before = sentence;
            sentence = Closing().Replace(Opening().Replace(sentence, ""), "");
        }

        return sentence.Trim(' ', ',', '.', '!', '?', ':', ';');
    }

    /// <summary>
    /// Repairs words that aren't in the vocabulary, but nearly are: "las t5" becomes "last 5", and "numbrs" becomes "numbers".
    /// </summary>
    public static List<string> Mend(IEnumerable<string> words, IReadOnlySet<string> vocabulary)
    {
        var mended = new List<string>();
        foreach (var word in words)
        {
            if (!vocabulary.Contains(word) && WordStuckToNumber().Match(word) is { Success: true } stuck)
                mended.AddRange([stuck.Groups[1].Value, stuck.Groups[2].Value]);
            else
                mended.Add(word);
        }

        for (var i = 0; i + 1 < mended.Count; i++)
        {
            if ((!vocabulary.Contains(mended[i]) || !vocabulary.Contains(mended[i + 1])) && vocabulary.Contains(mended[i] + mended[i + 1]))
            {
                mended[i] += mended[i + 1];
                mended.RemoveAt(i + 1);
            }
        }

        // One odd word alone is more likely chatter than a mistake.
        for (var i = 0; i < mended.Count && mended.Count > 1; i++)
        {
            var word = mended[i];
            if (vocabulary.Contains(word))
                continue;
            if (Misheard.TryGetValue(word, out var meant) && vocabulary.Contains(meant))
                mended[i] = meant;
            else if (word.Length >= 5 && vocabulary.Where(known => known.Length >= 5 && known[0] == word[0] && IsOneLetterOff(known, word)).Take(2).ToArray() is [var only])
                mended[i] = only;
        }

        return mended;
    }

    /// <summary>True or false for a yes or a no in someone's own words, such as "yeah, go ahead". Null when it is neither, or both.</summary>
    public static bool? YesOrNo(string sentence)
    {
        var words = PhraseMatcher.Normalize(sentence).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (!words.All(w => Yes.Contains(w) || No.Contains(w) || BesideYesOrNo.Contains(w)))
            return null;

        var yes = words.Any(Yes.Contains) || string.Join(' ', words) is "do it" or "go for it";
        var no = words.Any(No.Contains);
        // "Of course not" and "not sure" are a no. "Yes, no" is neither.
        return no ? (yes && words[0] is not ("of" or "not" or "no" or "i") ? null : false) : yes ? true : null;
    }

    /// <summary>
    /// Every phrase that a pattern allows. Words are separated by spaces, choices by bars, an underscore joins words into
    /// one choice, and "-" leaves the word out: "start|begin a|- new_game".
    /// </summary>
    public static IReadOnlyList<string> Phrases(string pattern) => PhrasesOf.GetOrAdd(pattern, static p =>
        [.. p.Split(' ').Aggregate((IEnumerable<string>)[""], (said, choices) =>
                said.SelectMany(s => choices.Split('|').Select(c => c == "-" ? s : $"{s} {c.Replace('_', ' ')}")))
            .Select(s => s.Trim()).Where(s => s.Length > 0).Distinct()]);

    private static readonly ConcurrentDictionary<string, IReadOnlyList<string>> PhrasesOf = new();

    /// <summary>One letter changed, added or left out.</summary>
    private static bool IsOneLetterOff(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 1)
            return false;

        var start = a.Zip(b).TakeWhile(pair => pair.First == pair.Second).Count();
        var (left, right) = (a[start..], b[start..]);
        return left.Length == right.Length ? left.Length == 0 || left[1..] == right[1..]
            : left.Length > right.Length ? left[1..] == right : left == right[1..];
    }
}
