using System.Globalization;
using PartyGameHelper.Core;

namespace PartyGameHelper.Games.ScoreBoard;

/// <summary>Players, numbered rounds, and a score for each player in each round.</summary>
public sealed class ScoreBoardSession : IGameSession
{
    // Together these keep the saved text under what the TV accepts.
    public const int MostPlayers = 20;
    public const int MostRounds = 60;
    public const int BiggestScore = 9999;

    /// <summary>The scene with the winner and the loser.</summary>
    public const string Podium = "podium";

    private const int MostUndos = 50;

    /// <summary>With "takes the lead" this stays under the 200 letters that the TV accepts.</summary>
    private const int LongestReadBack = 140;

    public static readonly GameCommand NextRound = new("next-round", "Next Round",
    [
        "next round", "add round", "add a round", "add next round", "new round", "start next round", "start the next round", "go to next round",
        .. Speech.Phrases("start|begin|add|open|create|play|have|go_to|move_to|move_on_to|make|- next|new|another|one_more|a round"),
        .. Speech.Phrases("end|finish|close round"), .. Speech.Phrases("round is|- over|finished|done|complete"), .. Speech.Phrases("time|ready for next round"),
    ], Icon: "M5 4.5v15L15.5 12zM19 4.5v15");

    public static readonly GameCommand Undo = new("undo", "Undo",
        ["undo", "undo that", "undo it", "undo last", "take that back", "take it back",
            .. Speech.Phrases("undo|revert|cancel|take_back last|- score|change|one|entry|mistake|that|it"),
            "that was wrong", "that was a mistake", "go one step back", "oops go back", "oops undo", "oops", "go back one step", "one step back"],
        Icon: "M9 5L4 10l5 5M4.5 10H14a5.5 5.5 0 010 11h-3");

    private readonly List<Player> _players;

    /// <summary>The board before each change, and what to say when it comes back. Not saved with the session.</summary>
    private readonly List<(Player[] Players, int Rounds, string Undone)> _history = [];

    private Moment? _moment;

    public ScoreBoardSession() : this([], 1) { }

    private ScoreBoardSession(List<Player> players, int rounds) => (_players, Rounds) = (players, rounds);

    /// <summary>In the order they were added, so that nobody's line moves during a game.</summary>
    public IReadOnlyList<Player> Players => _players;

    public int Rounds { get; private set; }

    public bool HasScores => _players.Any(p => p.Scores.Any(s => s is not null));

    /// <summary>Everyone with the highest total, or nobody before the first score.</summary>
    public IReadOnlyList<Player> Leaders =>
        HasScores ? [.. _players.Where(p => p.Total == _players.Max(other => other.Total))] : [];

    /// <summary>Everyone with the lowest total, or nobody while all totals are the same.</summary>
    public IReadOnlyList<Player> Last =>
        Leaders.Count == _players.Count ? [] : [.. _players.Where(p => HasScores && p.Total == _players.Min(other => other.Total))];

    /// <summary>
    /// Shown by the face beside the name: blushing in the lead, flexing for a comeback in last place, cool after overtaking
    /// somebody in the latest round, slipping after being overtaken, and otherwise goofy.
    /// </summary>
    public Mood MoodOf(Player player)
    {
        if (!HasScores || Leaders.Count == _players.Count)
            return Mood.Partying;
        if (Leaders.Contains(player))
            return Mood.Blushing;
        if (Last.Contains(player))
            return Mood.Flexing;

        // Compared with the places before the latest round that anyone has scored in.
        var latest = Enumerable.Range(0, Rounds).Last(round => _players.Any(p => p.Scores[round] is not null));
        int Place(Func<Player, int> total) => _players.Count(p => total(p) > total(player));
        var before = latest == 0 ? 0 : Place(p => p.Scores.Take(latest).Sum() ?? 0);
        var now = Place(p => p.Total);
        return latest == 0 || now == before ? Mood.Goofy : now < before ? Mood.Cool : Mood.Slipping;
    }

    public IReadOnlyList<GameCommand> Commands =>
        [.. Rounds < MostRounds && _players.Count > 0 ? [NextRound] : Array.Empty<GameCommand>(), .. _history.Count > 0 ? [Undo] : Array.Empty<GameCommand>()];

    public bool HasProgress => _players.Count > 0;

    public bool IsOver => false;

    public string Summary => $"{(_players.Count == 1 ? "1 player" : $"{_players.Count} players")}, round {Rounds}";

    public string ResetWarning => "This clears all the scores, and they can't be brought back. The players stay.";

    public IReadOnlyList<string> Examples => _players.Count == 0
        ? ["add player Manish", "add player Seema"]
        : [$"{_players[0].Name}, round {Rounds}, 5", "who is winning"];

    public IGameSession AfterReset() => new ScoreBoardSession([.. _players.Select(p => p with { Scores = [null] })], 1);

    public string? Run(string commandId)
    {
        if (!Commands.Any(c => c.Id == commandId))
            return null;

        if (commandId == NextRound.Id)
        {
            Remember($"Back to round {Rounds}");
            Rounds++;
            for (var i = 0; i < _players.Count; i++)
                _players[i] = _players[i] with { Scores = [.. _players[i].Scores, null] };
            _moment = new(MomentKind.Start);
            return $"Round {Rounds}.";
        }

        var (players, rounds, undone) = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        _players.Clear();
        _players.AddRange(players);
        Rounds = rounds;
        _moment = new(MomentKind.Oops);
        return $"{undone}.";
    }

    public string? Hear(string words) => ScoreBoardWords.Act(words, this);

    public IReadOnlyList<string>? Answer(string question)
    {
        if (ScoreBoardAnswers.To(question, this) is not { } answer)
            return null;

        _moment = answer.Moment;
        return answer.Parts;
    }

    public Moment? TakeMoment()
    {
        var moment = _moment;
        _moment = null;
        return moment;
    }

    /// <summary>Asking who is winning or losing also shows both of them. With nobody ahead there is nothing to show.</summary>
    public string? SceneFor(string question) =>
        Last.Count > 0 && ScoreBoardAnswers.AsksWhoIsWinningOrLosing(question, this) ? Podium : null;

    public string AddPlayer(string name)
    {
        if (Player.CleanName(name) is not { } clean)
            return "Say or type a name.";
        if (Named(clean) is { } there)
            return $"{there.Name} is already playing.";
        if (_players.Count == MostPlayers)
            return $"The board is full. It has room for {MostPlayers} players.";

        Remember($"{clean} is off the board again");
        var character = NextCharacter();
        _players.Add(new(clean, new int?[Rounds], character));
        _moment = new(MomentKind.Welcome, character);
        return $"{clean} is in.";
    }

    public string? RemovePlayer(string name)
    {
        if (Named(name) is not { } player)
            return null;

        Remember($"{player.Name} is back, with every point");
        _players.Remove(player);
        _moment = new(MomentKind.Goodbye, player.Character);
        return $"Goodbye, {player.Name}. Say undo to bring {player.Name} back.";
    }

    public string? RenamePlayer(string name, string newName)
    {
        if (Named(name) is not { } player || Player.CleanName(newName) is not { } clean || clean == player.Name)
            return null;
        if (Named(clean) is { } there && there != player)
            return $"{there.Name} is already playing.";

        Remember($"{clean} is {player.Name} again");
        _players[_players.IndexOf(player)] = player with { Name = clean };
        return $"{player.Name} is now {clean}.";
    }

    /// <summary>Fills in or corrects a score.</summary>
    /// <param name="round">Counted from 1.</param>
    public string? SetScore(string name, int round, int score)
    {
        if (Named(name) is not { } player || round < 1 || round > Rounds || score is < -BiggestScore or > BiggestScore)
            return null;
        if (player.Scores[round - 1] == score)
            return $"{player.Name}, {Spoken(score)} in round {round}.";

        var before = Leaders;
        var change = $"{player.Name}, {Spoken(score)} in round {round}";
        Remember($"{player.Name} is back to {Spoken(player.Scores[round - 1] ?? 0)} in round {round}");
        _players[_players.IndexOf(player)] = player with { Scores = [.. player.Scores.Select((there, i) => i == round - 1 ? score : there)] };

        var overtook = before.Count > 0 && Leaders is [var leader] && leader.Name == player.Name && before.All(p => p.Name != player.Name);
        _moment = new(overtook ? MomentKind.Lead : KindOf(score, round), player.Character);
        return overtook ? $"{change}. {player.Name} takes the lead!" : $"{change}.";
    }

    /// <summary>Fills in several scores of one round, which one undo takes back together.</summary>
    internal string SetScores(int round, IReadOnlyList<(Player Player, int Score)> scores)
    {
        var before = Leaders;
        Remember($"Round {round} is back to what it was");
        foreach (var (player, score) in scores)
            _players[_players.IndexOf(player)] = player with { Scores = [.. player.Scores.Select((there, i) => i == round - 1 ? score : there)] };

        var said = $"Round {round}. {string.Join(", ", scores.Select(s => $"{s.Player.Name} {Spoken(s.Score)}"))}.";
        if (said.Length > LongestReadBack)
            said = $"{scores.Count} scores are in for round {round}.";
        var overtook = before.Count > 0 && Leaders is [var leader] && before.All(p => p.Name != leader.Name) ? Leaders[0] : null;
        _moment = overtook is null ? new(MomentKind.Good) : new(MomentKind.Lead, overtook.Character);
        return overtook is null ? said : $"{said} {overtook.Name} takes the lead!";
    }

    /// <summary>A score that is the lowest of a complete round hurts, even above 0.</summary>
    private MomentKind KindOf(int score, int round)
    {
        var scores = _players.Select(p => p.Scores[round - 1]).ToList();
        var lowest = scores.Count > 1 && !scores.Contains(null) && scores.Count(s => s <= score) == 1;
        return score < 0 || (lowest && score > 0) ? MomentKind.Bad : score == 0 ? MomentKind.SoSo : MomentKind.Good;
    }

    /// <summary>One that nobody has yet, for as long as there are any.</summary>
    private int NextCharacter() => Enumerable.Range(0, CartoonCast.Characters.Count).MinBy(c => _players.Count(p => p.Character == c));

    /// <summary>Only the last round can go, so that the numbers of the others never change.</summary>
    public string? RemoveLastRound()
    {
        if (Rounds == 1)
            return null;

        Remember($"Round {Rounds} is back");
        Rounds--;
        for (var i = 0; i < _players.Count; i++)
            _players[i] = _players[i] with { Scores = [.. _players[i].Scores.SkipLast(1)] };
        return $"Round {Rounds + 1} is removed. Say undo to bring it back.";
    }

    /// <summary>
    /// The number of rounds on the first line, then a line such as "Manish|5,,12" for each player. The number of the
    /// character follows after another bar where it isn't the usual one for that line.
    /// </summary>
    public string Save() => string.Join('\n',
        [Rounds.ToString(CultureInfo.InvariantCulture), .. _players.Select((p, line) =>
            $"{p.Name}|{string.Join(',', p.Scores)}{(p.Character == UsualCharacter(line) ? "" : $"|{p.Character}")}")]);

    private static int UsualCharacter(int line) => line % CartoonCast.Characters.Count;

    public static ScoreBoardSession? Restore(string state)
    {
        var lines = state.Split('\n');
        if (!int.TryParse(lines[0], NumberStyles.None, CultureInfo.InvariantCulture, out var rounds)
            || rounds is < 1 or > MostRounds
            || lines.Length - 1 > MostPlayers)
            return null;

        var session = new ScoreBoardSession([], rounds);
        foreach (var line in lines.Skip(1))
        {
            if (line.Split('|') is not [var name, var written, .. { Length: <= 1 } own]
                || Player.CleanName(name) != name
                || session.Named(name) is not null
                || written.Split(',') is not { } parts
                || parts.Length != rounds)
                return null;

            var character = UsualCharacter(session._players.Count);
            if (own.Length == 1
                && (!int.TryParse(own[0], NumberStyles.None, CultureInfo.InvariantCulture, out character) || character >= CartoonCast.Characters.Count))
                return null;

            var scores = new int?[rounds];
            for (var i = 0; i < rounds; i++)
            {
                if (parts[i].Length == 0)
                    continue;
                if (!int.TryParse(parts[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var score)
                    || score is < -BiggestScore or > BiggestScore)
                    return null;
                scores[i] = score;
            }

            session._players.Add(new(name, scores, character));
        }

        return session;
    }

    public Player? Named(string name) => _players.Find(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Voices read "-5" as "five" more often than not.</summary>
    internal static string Spoken(int number) => number < 0 ? $"minus {-number}" : $"{number}";

    private void Remember(string undone)
    {
        _history.Add(([.. _players], Rounds, undone));
        if (_history.Count > MostUndos)
            _history.RemoveAt(0);
    }
}
