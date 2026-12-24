namespace PartyGameHelper.Core;

/// <summary>Commands that work the same way in every game.</summary>
public static class PlatformCommands
{
    public static readonly GameCommand OpenLast = new("open-last", "Open last session",
        ["open last session", "open the last session", "last session", "resume", "resume last session", "resume {game}", "continue", "continue {game}"]);

    public static readonly GameCommand StartNew = new("start-new", "Start new session",
        ["start new session", "start a new session", "new session", "start new game", "start a new game", "new game", "start {game}"],
        ConfirmFirst: true);

    public static readonly GameCommand Reset = new("reset", "Reset",
        ["reset", "reset {game}", "reset the board", "clear the board", "start over"],
        ConfirmFirst: true);

    public static readonly GameCommand Exit = new("exit", "Exit",
        ["exit", "exit {game}", "close {game}", "quit", "quit {game}"]);
}
