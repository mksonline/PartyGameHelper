namespace PartyGameHelper.Core;

/// <summary>Commands that work the same way in every game.</summary>
public static class PlatformCommands
{
    public static readonly GameCommand OpenLast = new("open-last", "Open last session",
        ["open last session", "open the last session", "last session", "resume", "resume last session", "resume {game}", "continue", "continue {game}",
            .. Speech.Phrases("open|reopen|resume|continue|load|restore|start|play|go_back_to|carry_on_with|- last|previous|old|saved|earlier|same session|game|one"),
            .. Speech.Phrases("resume|continue|reopen|load|carry_on_with session|game|playing"),
            .. Speech.Phrases("continue|resume|start|carry_on|pick_up|- from|- where we|i left_off|left|stopped")]);

    public static readonly GameCommand StartNew = new("start-new", "Start new session",
        ["start new session", "start a new session", "new session", "start new game", "start a new game", "new game", "start {game}",
            .. Speech.Phrases("start|begin|open|create|play new|fresh|another|brand_new game|session|{game}"),
            .. Speech.Phrases("start|begin|play game|playing|session|{game}_session|-"), "start fresh"],
        Question: "Do you want to start a new session?", AskOnlyIfProgressIsLost: true);

    /// <summary>Goes from a game's start screen back to the page with all games.</summary>
    public static readonly GameCommand AllGames = new("all-games", "All games",
        ["all games", "show all games", "back to all games", "other games", "home", "go home", "back", "go back",
            .. Speech.Phrases("go|take_me|take_us|bring_me|show|show_me|- back|- to|- all|other|list_of|main|home|- games|menu|screen|page").Where(p => p.Contains(' ') && !p.EndsWith("to screen") && !p.EndsWith("to page")),
            .. Speech.Phrases("change|switch|choose|play|open|- another|other|different|- game").Where(p => p.Contains(' '))]);

    /// <summary>Chooses a game on the page with all games, which opens its start screen.</summary>
    public static GameCommand Choose(IGame game) => new($"choose-{game.Id}", game.Name,
        [.. Names(game).SelectMany(name => new[] { name }
            .Concat(Speech.Phrases("open|play|choose|select|pick|launch|load|show|show_me|go_to|take_me_to|switch_to|change_to {name}").Select(p => p.Replace("{name}", name))))]);

    /// <summary>What a game may be called in speech.</summary>
    public static IReadOnlyList<string> Names(IGame game) => [game.Name, .. game.NameMishearings];

    public static readonly GameCommand Reset = new("reset", "Reset",
        ["reset", "reset {game}", "reset the game", "reset the board", "clear the board", "start over",
            .. Speech.Phrases("reset|restart|clear|empty|wipe|erase game|board|numbers|all_numbers|scores|all_scores|everything|all|it|session|{game}"), "restart",
            .. Speech.Phrases("start|begin game again|from_the_beginning|from_start|from_scratch|from_zero"), .. Speech.Phrases("start|begin again from_zero|from_scratch|from_the_beginning"), "start again", "start from scratch", "start from the beginning", "play again"],
        Question: "Do you want to reset this game?",
        Icon: "M4 4.5v5h5M4.6 9.5a8 8 0 11-.4 4.6");

    public static readonly GameCommand Exit = new("exit", "Exit",
        ["exit", "exit {game}", "exit the game", "close {game}", "quit", "quit {game}",
            .. Speech.Phrases("exit|quit|close|leave|end|finish|stop|get_out_of|come_out_of from|out_of|- game|session|{game}|playing|playing_game|playing_{game}|app|here"),
            "game over", "we are done", "we re done", "i am done playing", "i m done playing", "we are done playing", "we re done playing",
            .. Speech.Phrases("go|take_me|take_us - |back - |to home|main|start - |screen|page|menu").Where(p => p.StartsWith("take") || (p.StartsWith("go back") && p.Split(' ')[^1] is "screen" or "page" or "menu"))],
        Question: "Do you want to exit this game?",
        Icon: "M13 3.5H5.5v17H13M10.5 12H21M17 8l4 4-4 4");

    /// <summary>Ends a long answer. Only available while one is being read.</summary>
    public static readonly GameCommand Stop = new("stop", "Stop",
        ["stop", "stop it", "shut up", "keep quiet", "stop reading", "stop now", "stop talking", "enough", "that's enough", "quiet", "be quiet",
            "silence", "hush", "stop there", "stop here", "okay stop", "that is enough", "no more", "skip", "skip it"]);

    /// <summary>Answers <see cref="GameHost.Asking"/>. Only available while there is a question.</summary>
    public static readonly GameCommand Yes = new("yes", "Yes",
        ["yes", "yeah", "yep", "yes i do", "yes i want to", "yes do it", "yes sure", "sure", "confirm"]);

    /// <inheritdoc cref="Yes"/>
    public static readonly GameCommand No = new("no", "No",
        ["no", "nope", "no thanks", "no thank you", "no don't", "don't", "cancel", "go back", "keep playing", "no keep playing"]);
}
