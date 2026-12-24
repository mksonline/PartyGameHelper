namespace PartyGameHelper.Core;

/// <summary>
/// One thing the host can ask for. Buttons, voice and Matter all run commands by <see cref="Id"/>,
/// so an action behaves the same however it was asked for.
/// </summary>
/// <param name="Phrases">What a person might say. "{game}" stands for the game's name.</param>
/// <param name="Question">Asked on the screen and out loud before running it, or null to run it straight away.</param>
/// <param name="AskOnlyIfProgressIsLost">True to skip the question when no game in progress would be lost.</param>
/// <param name="Icon">Lines of a 24 by 24 icon as SVG path data. An upright phone shows it in place of the label.</param>
public sealed record GameCommand(string Id, string Label, IReadOnlyList<string> Phrases,
    string? Question = null, bool AskOnlyIfProgressIsLost = false, string? Icon = null);

/// <summary>A game the platform can host. Adding a game means implementing this and registering it.</summary>
public interface IGame
{
    /// <summary>Stable, lower-case id. Saved sessions are stored under it, so never change it.</summary>
    string Id { get; }

    string Name { get; }

    /// <summary>What speech recognition tends to write when someone says <see cref="Name"/>.</summary>
    IReadOnlyList<string> NameMishearings => [];

    string Description { get; }

    /// <summary>
    /// The game's own commands in button order. Their buttons always show, and are disabled
    /// while <see cref="IGameSession.Commands"/> leaves them out.
    /// </summary>
    IReadOnlyList<GameCommand> Commands { get; }

    /// <summary>
    /// Razor component that draws the game. It takes a string parameter "State" (what
    /// <see cref="IGameSession.Save"/> returned) and an optional RenderFragment "Controls".
    /// The phone and the TV both use it.
    /// </summary>
    Type BoardView { get; }

    /// <summary>Stylesheet for <see cref="BoardView"/>, relative to the site root.</summary>
    string StyleSheet { get; }

    IGameSession NewSession();

    /// <summary>Rebuilds a session, or returns null when the saved state is not valid.</summary>
    IGameSession? Restore(string state);
}

/// <summary>One play-through of a game.</summary>
public interface IGameSession
{
    /// <summary>The game's own commands that can run now. Reset, exit and sessions belong to the platform.</summary>
    IReadOnlyList<GameCommand> Commands { get; }

    /// <summary>False for an untouched session, which there is no harm in replacing.</summary>
    bool HasProgress { get; }

    bool IsOver { get; }

    /// <summary>Short progress text, such as "23 of 90 picked".</summary>
    string Summary { get; }

    /// <summary>Runs one of <see cref="Commands"/> and returns the words to speak, if any.</summary>
    string? Run(string commandId);

    /// <summary>
    /// Answers a spoken question about the session, or returns null when the words aren't one.
    /// A long answer comes in parts, and the player can stop it between them.
    /// </summary>
    IReadOnlyList<string>? Answer(string question) => null;

    /// <summary>The whole session as text. It is saved, and sent to the TV.</summary>
    string Save();
}

/// <summary>A session that also keeps who won what. The platform then shows the Winners button.</summary>
public interface IScoreKeeper
{
    /// <summary>One sentence for each win, such as "Seema completed first row", oldest first.</summary>
    IReadOnlyList<string> Wins { get; }

    /// <summary>Saves a win and returns the words to speak.</summary>
    /// <param name="guesses">What was announced. Recognizers are often unsure, so there can be several guesses, best first.</param>
    string RecordWin(IReadOnlyList<string> guesses);

    /// <summary>Takes back a win and returns the words to speak, or null when it isn't there.</summary>
    string? RemoveWin(string win);
}
