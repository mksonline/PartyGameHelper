using PartyGameHelper.Core;

namespace PartyGameHelper.Games.ScoreBoard;

/// <summary>Not a game itself: it keeps the scores of any game that is played in rounds.</summary>
public sealed class ScoreBoardGame : IGame
{
    public string Id => "score-board";

    public string Name => "Score Board";

    public IReadOnlyList<string> NameMishearings => ["scoreboard", "score bored", "scorebord", "score card", "scorecard", "the score board"];

    public string Description => "Keeps the score of any game you play in rounds, and tells you who is winning.";

    public IReadOnlyList<GameCommand> Commands => [ScoreBoardSession.NextRound, ScoreBoardSession.Undo];

    public Type BoardView => typeof(ScoreBoardView);

    public Type Thumbnail => typeof(ScoreBoardPicture);

    public string StyleSheet => "_content/PartyGameHelper.Games.ScoreBoard/score-board.css";

    public IGameSession NewSession() => new ScoreBoardSession();

    public IGameSession? Restore(string state) => ScoreBoardSession.Restore(state);
}
