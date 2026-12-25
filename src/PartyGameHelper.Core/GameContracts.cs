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
    /// The game's own commands in button order, the main one first. Their buttons always show, and are disabled
    /// while <see cref="IGameSession.Commands"/> leaves them out.
    /// </summary>
    IReadOnlyList<GameCommand> Commands { get; }

    /// <summary>
    /// Razor component that draws the game. It takes a string parameter "State" (what
    /// <see cref="IGameSession.Save"/> returned) and an optional RenderFragment "Controls".
    /// The phone and the TV both use it. A board that is also used to fill things in implements <see cref="IEditableBoard"/>.
    /// </summary>
    Type BoardView { get; }

    /// <summary>
    /// Razor component without parameters that draws the picture on the game's card, on the phone and on the TV.
    /// It fills a wide box whose shape changes, so keep what matters in the middle. Null for a card with only the name.
    /// </summary>
    Type? Thumbnail => null;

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
    /// Acts on a sentence that carries its own details, such as "Add player Manish", and returns the words to speak.
    /// Returns null, having changed nothing, when the words aren't such a sentence.
    /// </summary>
    string? Hear(string words) => null;

    /// <summary>
    /// What to suggest to someone who has just turned on the microphone, shown after "Say". Exact words go in quotes. Leave
    /// out made-up names, because people read them out loud.
    /// </summary>
    IReadOnlyList<string> Examples => [];

    /// <summary>
    /// Answers a spoken question about the session, or returns null when the words aren't one.
    /// A long answer comes in parts, and the player can stop it between them.
    /// </summary>
    IReadOnlyList<string>? Answer(string question) => null;

    /// <summary>
    /// A picture that the board shows while <see cref="Answer"/> is spoken, or null for none. The board gets this id
    /// in <see cref="ISceneBoard.Scene"/>.
    /// </summary>
    string? SceneFor(string question) => null;

    /// <summary>
    /// What just happened, for the cartoon theme to react to, or null for no reaction. The platform asks once after every
    /// <see cref="Run"/>, <see cref="Hear"/>, <see cref="Answer"/> or other change, so forget the moment when it is taken.
    /// The platform itself reacts to starting, opening and leaving a session.
    /// </summary>
    Moment? TakeMoment() => null;

    /// <summary>The session to go on with after a reset, or null for a completely new one.</summary>
    IGameSession? AfterReset() => null;

    /// <summary>What a reset would take away, shown under its question. Null for the usual warning.</summary>
    string? ResetWarning => null;

    /// <summary>The whole session as text. It is saved, and sent to the TV.</summary>
    string Save();
}

/// <summary>A <see cref="IGame.BoardView"/> that people also fill in, by tapping on it.</summary>
public interface IEditableBoard
{
    /// <summary>
    /// Changes the open session, saves it and speaks the words that the change returns. Null means that nothing changed.
    /// Not given on the TV, where the board can only be looked at.
    /// </summary>
    Func<Func<IGameSession, string?>, Task>? Change { get; set; }

    /// <summary>Asks a question, or runs a command, in the words that someone would say. Not given on the TV either.</summary>
    Func<string, Task>? Ask { get; set; }
}

/// <summary>A <see cref="IGame.BoardView"/> that can show a picture for a while, on the phone and on the TV.</summary>
public interface ISceneBoard
{
    /// <summary>What <see cref="IGameSession.SceneFor"/> returned, or null when there is nothing special to show.</summary>
    string? Scene { get; set; }
}

/// <summary>A session that also keeps who won what. The platform then shows the Winners button.</summary>
public interface IScoreKeeper
{
    /// <summary>One sentence for each win, such as "Seema completed first row", oldest first.</summary>
    IReadOnlyList<string> Wins { get; }

    /// <summary>Saves a win and returns the words to speak.</summary>
    /// <param name="guesses">What was announced. There can be several guesses, best first.</param>
    string RecordWin(IReadOnlyList<string> guesses);

    /// <summary>Which of the guesses to show, so that the person can check it before it is saved. There is at least one.</summary>
    string ClearestWin(IReadOnlyList<string> guesses) => guesses[0];

    /// <summary>True when the last announcement still needs a name or a prize. The next one can be just that.</summary>
    bool IsWinUnfinished => false;

    /// <summary>Drops the last announcement if it still needs something.</summary>
    void ForgetUnfinishedWin() { }

    /// <summary>True when who won or what was won isn't clear from the saved sentence.</summary>
    bool IsUnfinished(string win) => false;

    /// <summary>
    /// Corrects the name or the prize of a win. Returns the words to speak, or null when the win isn't there. When the new
    /// words aren't clear either, the reply asks for the missing part and the win stays as it was.
    /// </summary>
    string? CorrectWin(string win, string words) => null;

    /// <summary>Takes back a win and returns the words to speak, or null when it isn't there.</summary>
    string? RemoveWin(string win);
}
