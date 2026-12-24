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
        ["winning", "winner", "winners", "won", "wins", "win", "leading", "leader", "leaders", "lead", "first", "ahead", "top", "front", "highest", "best"];

    // "Loosing" is how "losing" is often written.
    private static readonly HashSet<string> Bottom =
        ["losing", "loosing", "loser", "losers", "looser", "lost", "loses", "lose", "last", "behind", "bottom", "lowest", "trailing", "worst"];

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

    /// <returns>What to say, in parts with a short pause between them, or null when it wasn't a question for this board.</returns>
    public static IReadOnlyList<string>? To(string question, ScoreBoardSession board)
    {
        var words = ScoreBoardWords.Split(question).ToList();
        var player = TakePlayer(words, board);
        var round = player is null ? null : TakeRound(words);
        if (words.Count == 0 || !words.All(Known.Contains))
            return null;

        var asksScore = words.Any(Scoring.Contains) || (words.Contains("how") && words.Contains("many"));
        if (player is not null)
            return asksScore ? [About(player, round, board)] : null;

        // "Did you win?" is meant for someone in the room.
        if (words.Contains("you") && !words.Any(w => w is "can" or "could" or "would" or "will"))
            return null;

        var asksWho = words.Any(w => w is "who" or "whos" or "which" or "what" or "whats" or "tell" or "say" or "show");
        if (asksWho && words.Any(Bottom.Contains))
            return [Last(board)];
        if (asksWho && words.Any(Top.Contains))
            return [First(board)];

        return words.Any(Scoring.Contains) && (asksWho || words.Any(Everyone.Contains) || words.Count == 1) ? All(board) : null;
    }

    private static string First(ScoreBoardSession board)
    {
        var leaders = board.Leaders;
        if (leaders.Count == 0)
            return Nothing(board);

        var points = Points(leaders[0].Total);
        return leaders.Count == 1
            ? ScoreBoardJokes.Winning(leaders[0].Name, points)
            : $"It's a tie! {Names(leaders)} share the lead with {points}. {ScoreBoardJokes.Tie()}";
    }

    private static string Last(ScoreBoardSession board)
    {
        if (!board.HasScores)
            return Nothing(board);

        var lowest = board.Players.Min(p => p.Total);
        var last = board.Players.Where(p => p.Total == lowest).ToArray();
        if (last.Length == board.Players.Count)
            return $"Nobody is losing, because {(last.Length == 1 ? "there is only one player" : "everybody has the same score")}. How civilized!";

        return last.Length == 1
            ? ScoreBoardJokes.Losing(last[0].Name, Points(lowest))
            : $"{Names(last)} are keeping each other company with {Points(lowest)}. The next round is theirs.";
    }

    private static string About(Player player, int? round, ScoreBoardSession board)
    {
        if (round is { } asked)
            return asked < 1 || asked > board.Rounds ? $"There is no round {asked} yet."
                : player.Scores[asked - 1] is { } score ? $"{player.Name} scored {ScoreBoardSession.Spoken(score)} in round {asked}."
                : $"{player.Name} has no score in round {asked} yet.";

        return player.Scores.All(s => s is null)
            ? $"{player.Name} hasn't scored yet. The suspense is wonderful."
            : ScoreBoardJokes.Score(player.Name, ScoreBoardSession.Spoken(player.Total));
    }

    /// <summary>Everyone from first to last, with each one's best round.</summary>
    private static IReadOnlyList<string> All(ScoreBoardSession board)
    {
        if (!board.HasScores)
            return [Nothing(board)];

        var lines = board.Players.OrderByDescending(p => p.Total).Select(p =>
        {
            var best = p.Scores.Max();
            return best is null
                ? $"{p.Name}, nothing yet."
                : $"{p.Name}, {Points(p.Total)}{(board.Rounds > 1 ? $", best round {p.Scores.ToList().IndexOf(best) + 1} with {ScoreBoardSession.Spoken(best.Value)}" : "")}.";
        });

        var parts = new List<string> { $"After {(board.Rounds == 1 ? "1 round" : $"{board.Rounds} rounds")}, from the top." };
        foreach (var line in lines.Append("A fine performance by all!"))
        {
            if (parts[^1].Length + line.Length + 1 <= LongestPart)
                parts[^1] += $" {line}";
            else
                parts.Add(line);
        }

        return parts;
    }

    private static string Nothing(ScoreBoardSession board) =>
        board.Players.Count == 0 ? "There are no players yet. Say add player, and a name." : ScoreBoardJokes.NoScores();

    private static string Names(IReadOnlyList<Player> players) => players.Count > 4
        ? $"{players.Count} players"
        : $"{string.Join(", ", players.SkipLast(1).Select(p => p.Name))} and {players[^1].Name}";

    private static string Points(int total) => total is 1 or -1 ? $"{ScoreBoardSession.Spoken(total)} point" : $"{ScoreBoardSession.Spoken(total)} points";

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
