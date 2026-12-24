using PartyGameHelper.Core;

namespace PartyGameHelper.Games.ScoreBoard;

/// <summary>
/// Answers questions about the scores, such as "who is winning", "how much did Prasun score" and "tell me everyone's score".
/// People word these in many ways, so it looks at the words used instead of listing whole sentences.
/// </summary>
public static class ScoreBoardAnswers
{
    /// <summary>The TV doesn't accept more than 200 letters at once.</summary>
    private const int LongestPart = 200;

    private static readonly HashSet<string> Top =
        ["winning", "winner", "winners", "won", "wins", "win", "leading", "leader", "leaders", "lead", "first", "ahead", "top", "front", "highest", "best", "most", "maximum"];

    // "Loosing" is how "losing" is often written.
    private static readonly HashSet<string> Bottom =
        ["losing", "loosing", "loser", "losers", "looser", "lost", "loses", "lose", "last", "behind", "bottom", "lowest", "trailing", "worst", "least", "fewest", "minimum"];

    private static readonly HashSet<string> Scoring =
        ["score", "scores", "scored", "scoring", "point", "points", "total", "totals", "doing", "got", "stats", "stat", "statistics", "standing", "standings", "status"];

    private static readonly HashSet<string> Everyone =
        ["all", "everyone", "everyones", "everybody", "everybodys", "every", "each", "players", "stats", "stat", "statistics", "standings", "scores", "totals", "board", "scoreboard"];

    /// <summary>One word outside these and the players' names means that the sentence was about something else.</summary>
    private static readonly HashSet<string> Known =
    [
        .. Top, .. Bottom, .. Scoring, .. Everyone,
        "who", "whos", "what", "whats", "how", "much", "many", "which", "player", "can", "could", "would", "will", "you", "i", "want", "to", "hear",
        "know", "me", "us", "the", "a", "of", "for", "at", "is", "are", "was", "were", "be", "has", "have", "had", "did", "does", "do", "s",
        "tell", "say", "speak", "read", "list", "announce", "give", "show", "repeat", "out", "loud", "so", "far", "now", "right", "currently",
        "in", "on", "by", "and", "with", "this", "that", "game", "till", "until", "again", "their", "his", "her", "one", "please",
    ];

    /// <returns>
    /// What to say, in parts with a short pause between them, and the moment it makes. Null when it wasn't a question for this board.
    /// </returns>
    public static (IReadOnlyList<string> Parts, Moment? Moment)? To(string question, ScoreBoardSession board)
    {
        var (topic, player, round) = Understand(question, board);
        return topic switch
        {
            Topic.OnePlayer => About(player!, round, board),
            Topic.Losing => Last(board),
            Topic.Winning => First(board),
            Topic.Everyone => All(board),
            _ => null,
        };
    }

    public static bool AsksWhoIsWinningOrLosing(string question, ScoreBoardSession board) =>
        Understand(question, board).Topic is Topic.Winning or Topic.Losing;

    private enum Topic { SomethingElse, OnePlayer, Winning, Losing, Everyone }

    private static (Topic Topic, Player? Player, int? Round) Understand(string question, ScoreBoardSession board)
    {
        var words = ScoreBoardWords.Split(question).ToList();
        var player = TakePlayer(words, board);
        var round = player is null ? null : TakeRound(words);
        if (words.Count == 0 || !words.All(Known.Contains))
            return default;

        // "Is Prasun winning?" is best answered with who is.
        if (player is not null && round is null && words[0] == "is" && words.Any(w => Top.Contains(w) || Bottom.Contains(w)))
            return (words.Any(Bottom.Contains) ? Topic.Losing : Topic.Winning, null, null);
        if (player is not null)
            return words.Any(Scoring.Contains) || (words.Contains("how") && words.Contains("many")) ? (Topic.OnePlayer, player, round) : default;

        // "Did you win?" is meant for someone in the room.
        if (words.Contains("you") && !words.Any(w => w is "can" or "could" or "would" or "will"))
            return default;

        var asksWho = words.Any(w => w is "who" or "whos" or "which" or "what" or "whats" or "tell" or "say" or "show");
        if (asksWho && words.Any(Bottom.Contains))
            return (Topic.Losing, null, null);
        if (asksWho && words.Any(Top.Contains))
            return (Topic.Winning, null, null);

        return words.Any(Scoring.Contains) && (asksWho || words.Any(Everyone.Contains) || words.Count == 1) ? (Topic.Everyone, null, null) : default;
    }

    private static (IReadOnlyList<string>, Moment?) First(ScoreBoardSession board)
    {
        var leaders = board.Leaders;
        if (leaders.Count == 0)
            return Nothing(board);

        var points = Points(leaders[0].Total);
        return ([leaders.Count == 1 ? $"{leaders[0].Name} is winning, with {points}." : $"It's a tie! {Names(leaders)} are winning, with {points}."],
            new(MomentKind.Winning, leaders[0].Character));
    }

    private static (IReadOnlyList<string>, Moment?) Last(ScoreBoardSession board)
    {
        if (!board.HasScores)
            return Nothing(board);

        var last = board.Last;
        return last.Count switch
        {
            0 => ([board.Players.Count == 1 ? "Nobody is losing. There is only one player." : "Nobody is losing. Everybody has the same score."], new(MomentKind.SoSo)),
            1 => ([$"{last[0].Name} is last, with {Points(last[0].Total)}. Go, {last[0].Name}, go!"], new(MomentKind.Losing, last[0].Character)),
            _ => ([$"{Names(last)} are last, with {Points(last[0].Total)}. Go, team, go!"], new(MomentKind.Losing, last[0].Character)),
        };
    }

    private static (IReadOnlyList<string>, Moment?) About(Player player, int? round, ScoreBoardSession board)
    {
        if (round is { } asked)
            return asked < 1 || asked > board.Rounds ? ([$"There is no round {asked} yet."], null)
                : ([$"{player.Name} scored {ScoreBoardSession.Spoken(player.Scores[asked - 1] ?? 0)} in round {asked}."], React(player.Scores[asked - 1] ?? 0));

        return ([$"{player.Name} scored {ScoreBoardSession.Spoken(player.Total)}."], React(player.Total));

        Moment React(int score) => new(score > 0 ? MomentKind.Good : score == 0 ? MomentKind.SoSo : MomentKind.Bad, player.Character);
    }

    /// <summary>Everyone from first to last, with each one's best round.</summary>
    private static (IReadOnlyList<string>, Moment?) All(ScoreBoardSession board)
    {
        if (!board.HasScores)
            return Nothing(board);

        var lines = board.Players.OrderByDescending(p => p.Total).Select(p =>
        {
            var scores = p.Scores.Select(s => s ?? 0).ToList();
            var best = scores.Max();
            return scores.All(s => s == 0) || board.Rounds == 1
                ? $"{p.Name}, {Points(p.Total)}."
                : $"{p.Name}, {Points(p.Total)}, best round {scores.IndexOf(best) + 1} with {ScoreBoardSession.Spoken(best)}.";
        });

        var parts = new List<string> { board.Rounds == 1 ? "After 1 round." : $"After {board.Rounds} rounds." };
        foreach (var line in lines.Append("Well played, everybody!"))
        {
            if (parts[^1].Length + line.Length + 1 <= LongestPart)
                parts[^1] += $" {line}";
            else
                parts.Add(line);
        }

        return (parts, new(MomentKind.Suspense));
    }

    private static (IReadOnlyList<string>, Moment?) Nothing(ScoreBoardSession board) =>
        ([board.Players.Count == 0 ? "Nobody is playing yet. Say add player, and a name." : "There are no scores yet."], new(MomentKind.SoSo));

    internal static string Names(IReadOnlyList<Player> players) => players.Count > 4
        ? $"{players.Count} players"
        : players.Count == 1 ? players[0].Name
        : $"{string.Join(", ", players.SkipLast(1).Select(p => p.Name))} and {players[^1].Name}";

    internal static string Points(int total) => total is 1 or -1 ? $"{ScoreBoardSession.Spoken(total)} point" : $"{ScoreBoardSession.Spoken(total)} points";

    private static Player? TakePlayer(List<string> words, ScoreBoardSession board)
    {
        // Ordinary words come last, so that a player called Will or May is still found by name.
        foreach (var skipKnown in new[] { true, false })
        {
            for (var i = 0; i < words.Count; i++)
            {
                if (skipKnown && Known.Contains(words[i]))
                    continue;
                if (ScoreBoardWords.FindPlayer([.. words.Skip(i)], board) is not { } found || (!skipKnown && !IsExact(words, i, found)))
                    continue;

                words.RemoveRange(i, found.Length);
                return found.Player;
            }
        }

        return null;
    }

    private static bool IsExact(List<string> words, int at, (Player Player, int Length) found) =>
        string.Concat(ScoreBoardWords.Split(found.Player.Name)) == string.Concat(words.Skip(at).Take(found.Length));

    private static int? TakeRound(List<string> words)
    {
        var at = words.IndexOf("round");
        if (at < 0 || ScoreBoardWords.Number([.. words], at + 1, soundsLike: true) is not { } number)
            return null;

        words.RemoveRange(at, number.Next - at);
        return number.Value;
    }
}
