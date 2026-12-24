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

    private const int MostUndos = 50;

    public static readonly GameCommand NextRound = new("next-round", "Next Round",
    [
        "next round", "add round", "add a round", "add next round", "new round", "start next round", "start the next round", "go to next round",
    ], Icon: "M5 4.5v15L15.5 12zM19 4.5v15");

    public static readonly GameCommand Undo = new("undo", "Undo",
        ["undo", "undo that", "undo it", "undo last", "take that back", "take it back"],
        Icon: "M9 5L4 10l5 5M4.5 10H14a5.5 5.5 0 010 11h-3");

    private readonly List<Player> _players;

    /// <summary>The board before each change, and what to say when it comes back. Not saved with the session.</summary>
    private readonly List<(Player[] Players, int Rounds, string Undone)> _history = [];

    public ScoreBoardSession() : this([], 1) { }

    private ScoreBoardSession(List<Player> players, int rounds) => (_players, Rounds) = (players, rounds);

    /// <summary>In the order they were added, so that nobody's line moves during a game.</summary>
    public IReadOnlyList<Player> Players => _players;

    public int Rounds { get; private set; }

    public bool HasScores => _players.Any(p => p.Scores.Any(s => s is not null));

    /// <summary>Everyone with the highest total, or nobody before the first score.</summary>
    public IReadOnlyList<Player> Leaders =>
        HasScores ? [.. _players.Where(p => p.Total == _players.Max(other => other.Total))] : [];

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
            return $"Round {Rounds}. {ScoreBoardJokes.NewRound()}";
        }

        var (players, rounds, undone) = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        _players.Clear();
        _players.AddRange(players);
        Rounds = rounds;
        return $"{undone}.";
    }

    public string? Hear(string words) => ScoreBoardWords.Act(words, this);

    public IReadOnlyList<string>? Answer(string question) => ScoreBoardAnswers.To(question, this);

    public string AddPlayer(string name)
    {
        if (Player.CleanName(name) is not { } clean)
            return "Say or type a name.";
        if (Named(clean) is { } there)
            return $"{there.Name} is already playing.";
        if (_players.Count == MostPlayers)
            return $"The board is full. It has room for {MostPlayers} players.";

        Remember($"{clean} is off the board again");
        _players.Add(new(clean, new int?[Rounds]));
        return $"{clean} is in. {ScoreBoardJokes.Welcome()}";
    }

    public string? RemovePlayer(string name)
    {
        if (Named(name) is not { } player)
            return null;

        Remember($"{player.Name} is back, with every point");
        _players.Remove(player);
        return $"Goodbye, {player.Name}. {ScoreBoardJokes.Goodbye()}";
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

    /// <summary>Fills in or corrects a score. Null clears it.</summary>
    /// <param name="round">Counted from 1.</param>
    public string? SetScore(string name, int round, int? score)
    {
        if (Named(name) is not { } player || round < 1 || round > Rounds || score is < -BiggestScore or > BiggestScore)
            return null;
        if (player.Scores[round - 1] == score)
            return score is null ? null : $"{player.Name}, {Spoken(score.Value)} in round {round}.";

        var before = Leaders;
        var change = score is { } points ? $"{player.Name}, {Spoken(points)} in round {round}" : $"{player.Name}, round {round} cleared";
        Remember(player.Scores[round - 1] is { } old ? $"{player.Name} is back to {Spoken(old)} in round {round}" : $"{player.Name} has no score in round {round} again");
        _players[_players.IndexOf(player)] = player with { Scores = [.. player.Scores.Select((there, i) => i == round - 1 ? score : there)] };

        var overtook = before.Count > 0 && Leaders is [var leader] && leader.Name == player.Name && before.All(p => p.Name != player.Name);
        return overtook ? $"{change}. {ScoreBoardJokes.NewLeader(player.Name)}" : $"{change}.";
    }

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

    /// <summary>The number of rounds on the first line, then a line such as "Manish|5,,12" for each player.</summary>
    public string Save() => string.Join('\n',
        [Rounds.ToString(CultureInfo.InvariantCulture), .. _players.Select(p => $"{p.Name}|{string.Join(',', p.Scores)}")]);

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
            if (line.Split('|') is not [var name, var written]
                || Player.CleanName(name) != name
                || session.Named(name) is not null
                || written.Split(',') is not { } parts
                || parts.Length != rounds)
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

            session._players.Add(new(name, scores));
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
