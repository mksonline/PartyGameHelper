namespace PartyGameHelper.Core;

/// <summary>Commands that work the same way in every game.</summary>
public static class PlatformCommands
{
    public static readonly GameCommand OpenLast = new("open-last", "Open last session",
        ["open last session", "open the last session", "last session", "resume", "resume last session", "resume {game}", "continue", "continue {game}"]);

    public static readonly GameCommand StartNew = new("start-new", "Start new session",
        ["start new session", "start a new session", "new session", "start new game", "start a new game", "new game", "start {game}"],
        Question: "Do you want to start a new session?", AskOnlyIfProgressIsLost: true);

    public static readonly GameCommand Reset = new("reset", "Reset",
        ["reset", "reset {game}", "reset the game", "reset the board", "clear the board", "start over"],
        Question: "Do you want to reset this game?");

    public static readonly GameCommand Exit = new("exit", "Exit",
        ["exit", "exit {game}", "exit the game", "close {game}", "quit", "quit {game}"],
        Question: "Do you want to exit this game?");

    /// <summary>Ends a long answer. Only available while one is being read.</summary>
    public static readonly GameCommand Stop = new("stop", "Stop",
        ["stop", "stop it", "stop reading", "stop now", "stop talking", "enough", "that's enough", "quiet", "be quiet"]);

    /// <summary>Answers <see cref="GameHost.Asking"/>. Only available while there is a question.</summary>
    public static readonly GameCommand Yes = new("yes", "Yes",
        ["yes", "yeah", "yep", "yes i do", "yes i want to", "yes do it", "yes sure", "sure", "confirm"]);

    /// <inheritdoc cref="Yes"/>
    public static readonly GameCommand No = new("no", "No",
        ["no", "nope", "no thanks", "no thank you", "no don't", "don't", "cancel", "go back", "keep playing", "no keep playing"]);
}
