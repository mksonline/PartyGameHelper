namespace PartyGameHelper.Core;

/// <summary>
/// What just happened, in terms that fit any game. A game says only this. The sound, the short word, the voice and the
/// face come from <see cref="CartoonCast"/>, so every game shares one cartoon theme.
/// </summary>
/// <param name="Character">Which of <see cref="CartoonCast.Characters"/> reacts, or null for any of them.</param>
public sealed record Moment(MomentKind Kind, int? Character = null);

public enum MomentKind
{
    /// <summary>Something routine. A small sound without a word or a face, for what happens many times in a game.</summary>
    Tick,

    /// <summary>A session or a round begins.</summary>
    Start,

    /// <summary>Somebody joins, or comes back.</summary>
    Welcome,

    Goodbye,
    Good,

    /// <summary>Neither good nor bad, such as a score of 0.</summary>
    SoSo,

    Bad,

    /// <summary>Somebody takes the lead.</summary>
    Lead,

    /// <summary>The answer to who is winning.</summary>
    Winning,

    /// <summary>The answer to who is losing.</summary>
    Losing,

    /// <summary>Somebody wins a prize or the game.</summary>
    BigWin,

    /// <summary>The game is complete.</summary>
    Finale,

    /// <summary>A list of results follows.</summary>
    Suspense,

    /// <summary>Something is taken back.</summary>
    Oops,
}

/// <summary>What a cartoon face looks like. The face itself is drawn by the Face component in PartyGameHelper.UI.</summary>
public enum Mood
{
    /// <summary>A party hat and a blower.</summary>
    Partying,

    /// <summary>In the lead, and very shy about it.</summary>
    Blushing,

    /// <summary>Doing well, behind sunglasses.</summary>
    Cool,

    /// <summary>Met a banana peel.</summary>
    Slipping,

    /// <summary>Nobody home.</summary>
    Goofy,

    /// <summary>Preparing a comeback.</summary>
    Flexing,

    /// <summary>Under a private rain cloud.</summary>
    Sobbing,
}

/// <summary>How the theme reacts to a <see cref="Moment"/>. It comes before the words that a game speaks, never over them.</summary>
/// <param name="Words">Called out in the character's voice, and shown for a moment. Empty for only a sound.</param>
/// <param name="Sound">A sound in voice.js.</param>
/// <param name="Character">Index in <see cref="CartoonCast.Characters"/>.</param>
/// <param name="Pitch">1 is a normal voice, 2 the highest.</param>
/// <param name="Rate">1 is a normal speed.</param>
public sealed record Reaction(string Words, string Sound, Mood Mood, int Character, double Pitch, double Rate);

/// <summary>A cartoon character, with a voice of its own.</summary>
/// <param name="Skin">The color of its face.</param>
public sealed record CartoonCharacter(string Name, string Skin, double Pitch, double Rate);

/// <summary>
/// The cartoon characters, and what they call out. All words of the theme are here. They have to suit every game, so
/// none of them may belong to one game or sport.
/// </summary>
public sealed class CartoonCast
{
    /// <summary>Saved sessions refer to these by index, so only add new ones at the end.</summary>
    public static IReadOnlyList<CartoonCharacter> Characters { get; } =
    [
        new("Mouse", "#cdbdf0", 2, 1.15),
        new("Bear", "#d99a5b", .4, .8),
        new("Bunny", "#ffc4d6", 1.7, 1.35),
        new("Goblin", "#a9dc62", .65, 1.15),
        new("Chick", "#ffd93d", 1.9, .9),
        new("Dragon", "#74d3dc", .3, 1),
        new("Cat", "#ffab5e", 1.4, .85),
        new("Alien", "#8fe6b0", 1.2, 1.5),
    ];

    private static readonly Dictionary<MomentKind, (string Sound, Mood Mood, string[] Words)> Reactions = new()
    {
        [MomentKind.Tick] = ("pop", Mood.Goofy, []),
        [MomentKind.Start] = ("rev", Mood.Partying, ["Gear up!", "Here we go!", "Ready? Go!", "Off we go!"]),
        [MomentKind.Welcome] = ("boing", Mood.Partying, ["Hello!", "Hi there!", "Ta-da!", "Yay!"]),
        [MomentKind.Goodbye] = ("zoom", Mood.Goofy, ["Bye-bye!", "See you!", "Off I go!"]),
        [MomentKind.Good] = ("slide-up", Mood.Cool, ["Great!", "Wow!", "Yes!", "Super!", "Yum!", "Nice!"]),
        [MomentKind.SoSo] = ("boing", Mood.Goofy, ["Uh!", "Hmm!", "Oh well!", "Huh?"]),
        [MomentKind.Bad] = ("slide-down", Mood.Slipping, ["Ouch!", "Oops!", "Uh-oh!", "Eek!", "Oof!"]),
        [MomentKind.Lead] = ("twinkle", Mood.Blushing, ["Hooray!", "Wow, wow!", "Look at me!"]),
        [MomentKind.Winning] = ("twinkle", Mood.Blushing, ["Tee-hee!", "Who, me?", "Oh, stop it!"]),
        [MomentKind.Losing] = ("sad", Mood.Sobbing, ["Boo-hoo!", "Oh no!", "Sniff, sniff!"]),
        [MomentKind.BigWin] = ("cheer", Mood.Partying, ["Hooray!", "Woo-hoo!", "Yippee!"]),
        [MomentKind.Finale] = ("cheer", Mood.Partying, ["Ta-da!", "All done!", "Phew!"]),
        [MomentKind.Suspense] = ("drum-roll", Mood.Goofy, ["Ta-da!", "Listen up!", "Psst!"]),
        [MomentKind.Oops] = ("rewind", Mood.Slipping, ["Whoops!", "Oopsie!", "Back up!"]),
    };

    private string? _last;

    public Reaction React(Moment moment)
    {
        var (sound, mood, words) = Reactions[moment.Kind];
        var character = (moment.Character ?? Random.Shared.Next(Characters.Count)) % Characters.Count;
        var word = "";
        if (words.Length > 0)
        {
            // The same word twice in a row stops being funny.
            var others = words.Where(w => w != _last).ToArray();
            _last = word = others[Random.Shared.Next(others.Length)];
        }

        var (_, _, pitch, rate) = Characters[character];
        return new(word, sound, mood, character, pitch, rate);
    }
}
