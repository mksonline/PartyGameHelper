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
        ["winning", "winner", "winners", "won", "wins", "win", "leading", "leader", "leaders", "lead", "first", "ahead", "top", "front", "highest", "best", "most", "maximum", "champion"];

    // "Loosing" is how "losing" is often written.
    private static readonly HashSet<string> Bottom =
        ["losing", "loosing", "loser", "losers", "looser", "lost", "loses", "lose", "last", "behind", "bottom", "lowest", "trailing", "worst", "least", "fewest", "minimum"];

    private static readonly HashSet<string> Scoring =
        ["score", "scores", "scored", "scoring", "point", "points", "total", "totals", "doing", "got", "made", "tally", "stats", "stat", "statistics", "standing", "standings", "status", "leaderboard"];

    private static readonly HashSet<string> Everyone =
        ["all", "everyone", "everyones", "everybody", "everybodys", "every", "each", "players", "stats", "stat", "statistics", "standings", "scores", "totals", "board", "scoreboard", "leaderboard"];

    /// <summary>One word outside these and the players' names means that the sentence was about something else.</summary>
    private static readonly HashSet<string> Known =
    [
        .. Top, .. Bottom, .. Scoring, .. Everyone,
        "who", "whos", "what", "whats", "how", "much", "many", "which", "player", "can", "could", "would", "will", "you", "i", "want", "to", "hear",
        "know", "me", "us", "the", "a", "of", "for", "at", "is", "are", "was", "were", "be", "has", "have", "had", "did", "does", "do", "s",
        "tell", "say", "speak", "read", "list", "announce", "give", "show", "repeat", "out", "loud", "so", "far", "now", "right", "currently",
        "in", "on", "by", "and", "with", "this", "that", "game", "till", "until", "again", "their", "his", "her", "one", "please", "come", "coming", "came", "played", "playing", "play", "there", "people", "names", "get", "much", "we", "it", "beating", "number", "badly", "where", "far",
        "declare", "reveal", "name", "any", "anyone", "anybody", "date", "yet",
    ];

    private static readonly HashSet<string> Placing = ["position", "place", "places", "rank", "ranks", "ranked", "ranking", "rankings", "placed", "standing", "stand", "stands"];

    /// <summary>"Who hasn't scored yet" and "who is left in this round".</summary>
    private static readonly HashSet<string> Missing = ["hasnt", "havent", "missing", "pending", "remaining", "left"];

    private static readonly HashSet<string> Vocabulary = [.. Known, .. Placing, .. Missing, .. ScoreBoardWords.Ordinals.Skip(1), "round", "rounds"];

    /// <returns>
    /// What to say, in parts with a short pause between them, and the moment it makes. Null when it wasn't a question for this board.
    /// </returns>
    public static (IReadOnlyList<string> Parts, Moment? Moment)? To(string question, ScoreBoardSession board)
    {
        var (topic, player, round) = Understand(question, board);
        return topic switch
        {
            Topic.OnePlayer => About(player!, round, board),
            Topic.Position => ([Position(player!, board)], null),
            Topic.Losing => Last(board),
            Topic.Winning => First(board),
            Topic.Everyone => All(board),
            Topic.InPlace => InPlace(round!.Value, board),
            Topic.RoundWinner or Topic.RoundLoser or Topic.RoundScores => InRound(topic, round!.Value, board),
            Topic.WhichRound => ([$"This is round {board.Rounds}."], null),
            Topic.Players => Playing(board),
            Topic.NotScored => NotScored(round!.Value, board),
            _ => null,
        };
    }

    public static bool AsksWhoIsWinningOrLosing(string question, ScoreBoardSession board) =>
        Understand(question, board).Topic is Topic.Winning or Topic.Losing;

    private enum Topic
    {
        SomethingElse, OnePlayer, Position, Winning, Losing, Everyone, InPlace, RoundWinner, RoundLoser, RoundScores, WhichRound, Players, NotScored,
    }

    /// <summary>The number is a round, or for <see cref="Topic.InPlace"/> a place.</summary>
    private static (Topic Topic, Player? Player, int? Number) Understand(string question, ScoreBoardSession board)
    {
        var words = ScoreBoardWords.Split(question).ToList();
        // The game's name alone asks nothing.
        if (words is ["score", "board"] or ["scoreboard"])
            return default;
        var player = TakePlayer(words, board);
        words = Speech.Mend(words, Vocabulary);
        // "Number one" is the leader, and a "1" would otherwise be a word from somewhere else.
        var numberOne = words.IndexOf("number") is >= 0 and var at && at + 1 < words.Count && words[at + 1] is "one" or "1";
        if (numberOne)
            words.RemoveRange(words.IndexOf("number"), 2);
        var saysRound = words.Contains("round") || words.Contains("rounds");
        var round = ScoreBoardWords.TakeRound(words, board, orLast: true);
        words.RemoveAll(w => w is "round" or "rounds");

        int? place = null;
        for (var i = 0; i < words.Count && round is null && !saysRound; i++)
        {
            if (ScoreBoardWords.Place(words[i]) is not (>= 2 and var there))
                continue;
            place = there;
            words.RemoveAt(i);
            break;
        }

        if (player is null && words is ["who" or "whos" or "whose" or "which" or "anyone" or "anybody", ..] && words.Any(Missing.Contains)
            && words is not ["who", "left"] && words.All(w => Known.Contains(w) || Missing.Contains(w) || w is "whose" or "still"))
            return (Topic.NotScored, null, round ?? board.Rounds);

        if (words.Count == 0 || !words.All(w => Known.Contains(w) || Placing.Contains(w)))
            return default;

        var top = numberOne || words.Any(Top.Contains);
        var bottom = words.Any(Bottom.Contains);
        var scoring = words.Any(Scoring.Contains);

        if (player is not null)
        {
            if (round is null && (words.Any(Placing.Contains) || (words.Contains("far") && words.Any(w => w is "behind" or "ahead")) || (place is not null && words[0] == "is")))
                return (Topic.Position, player, null);
            // "Is Prasun winning?" is best answered with who is.
            if (round is null && words[0] == "is" && (top || bottom))
                return (bottom ? Topic.Losing : Topic.Winning, null, null);
            return scoring || words.Contains("get") || words is ["what" or "whats", "on"] or ["what", "is", "on"] || (words.Contains("how") && words.Any(w => w is "many" or "much")) ? (Topic.OnePlayer, player, round) : default;
        }

        // "Did you win?" is meant for someone in the room.
        if (words.Contains("you") && !words.Any(w => w is "can" or "could" or "would" or "will"))
            return default;

        var asksWho = words.Any(w => w is "who" or "whos" or "which" or "what" or "whats" or "tell" or "say" or "show"
            or "announce" or "declare" or "reveal" or "name" or "any" or "anyone" or "anybody");
        if (round is not null)
            return asksWho && bottom ? (Topic.RoundLoser, null, round) : asksWho && top ? (Topic.RoundWinner, null, round)
                : scoring || (words[0] == "how" && words.Contains("do")) ? (Topic.RoundScores, null, round) : default;
        if (saysRound)
            return !top && !bottom && !scoring && words.Any(w => w is "which" or "what" or "whats" or "how") ? (Topic.WhichRound, null, null) : default;
        if (place is not null)
            return asksWho && !bottom ? (Topic.InPlace, null, place) : default;

        if (asksWho && bottom)
            return (Topic.Losing, null, null);
        if (asksWho && top)
            return (Topic.Winning, null, null);
        if (words.Contains("playing") || (words.Any(w => w is "player" or "players" or "people" or "names") && !scoring && !words.Contains("coming")))
            return asksWho || words.Any(w => w is "how" or "list" or "read" or "all") ? (Topic.Players, null, null) : default;

        return (scoring || words.Any(Placing.Contains)) && (asksWho || words.Any(Everyone.Contains) || words.Count(w => w != "the") == 1 || words[0] == "where") ? (Topic.Everyone, null, null) : default;
    }

    private static string Position(Player player, ScoreBoardSession board) =>
        $"{player.Name} is number {board.Players.Count(p => p.Total > player.Total) + 1} of {board.Players.Count}, with {Points(player.Total)}.";

    private static (IReadOnlyList<string>, Moment?) InPlace(int place, ScoreBoardSession board)
    {
        if (!board.HasScores)
            return Nothing(board);

        var there = board.Players.Where(p => board.Players.Count(other => other.Total > p.Total) + 1 == place).ToList();
        return ([there.Count == 0 ? $"Nobody is number {place}." : $"{Names(there)} {(there.Count == 1 ? "is" : "are")} number {place}, with {Points(there[0].Total)}."],
            there.Count == 0 ? new(MomentKind.SoSo) : new(MomentKind.Good, there[0].Character));
    }

    private static (IReadOnlyList<string>, Moment?) InRound(Topic topic, int round, ScoreBoardSession board)
    {
        if (round < 1 || round > board.Rounds)
            return ([$"There is no round {round} yet."], null);

        var scored = board.Players.Where(p => p.Scores[round - 1] is not null).ToList();
        if (scored.Count == 0)
            return ([$"There are no scores in round {round} yet."], new(MomentKind.SoSo));

        if (topic == Topic.RoundScores)
            return (InParts($"Round {round}.", scored.OrderByDescending(p => p.Scores[round - 1]).Select(p => $"{p.Name}, {ScoreBoardSession.Spoken(p.Scores[round - 1]!.Value)}.")), null);

        var wanted = topic == Topic.RoundWinner ? scored.Max(p => p.Scores[round - 1]!.Value) : scored.Min(p => p.Scores[round - 1]!.Value);
        var those = scored.Where(p => p.Scores[round - 1] == wanted).ToList();
        return ([$"{Names(those)} {(topic == Topic.RoundWinner ? "won" : "had the least in")} round {round}, with {ScoreBoardSession.Spoken(wanted)}."],
            new(topic == Topic.RoundWinner ? MomentKind.Good : MomentKind.SoSo, those[0].Character));
    }

    private static (IReadOnlyList<string>, Moment?) NotScored(int round, ScoreBoardSession board)
    {
        if (board.Players.Count == 0)
            return Nothing(board);
        if (round < 1 || round > board.Rounds)
            return ([$"There is no round {round} yet."], null);

        var waiting = board.Players.Where(p => p.Scores[round - 1] is null).ToList();
        return ([waiting.Count == 0 ? $"Everybody has a score in round {round}." : $"{Names(waiting)} {(waiting.Count == 1 ? "has" : "have")} no score in round {round} yet."], null);
    }

    private static (IReadOnlyList<string>, Moment?) Playing(ScoreBoardSession board)
    {
        var players = board.Players;
        if (players.Count == 0)
            return Nothing(board);
        return (InParts(players.Count == 1 ? "1 player:" : $"{players.Count} players:", players.Count <= 4 ? [$"{Names(players)}."]
            : players.Select((p, i) => i == players.Count - 1 ? $"and {p.Name}." : $"{p.Name},")), null);
    }

    private static List<string> InParts(string opening, IEnumerable<string> lines)
    {
        var parts = new List<string> { opening };
        foreach (var line in lines)
        {
            if (parts[^1].Length + line.Length + 1 <= LongestPart)
                parts[^1] += $" {line}";
            else
                parts.Add(line);
        }

        return parts;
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

        var parts = InParts(board.Rounds == 1 ? "After 1 round." : $"After {board.Rounds} rounds.", lines.Append("Well played, everybody!"));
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
}
