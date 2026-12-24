namespace PartyGameHelper.Games.ScoreBoard;

/// <summary>
/// The playful half of what the board says. The jokes are about the game and the score, never about the person,
/// and whoever is last gets encouragement.
/// </summary>
public static class ScoreBoardJokes
{
    public static string Welcome() => Any(
        "May the dice be kind.", "Snacks are on the left, glory is on the right.", "Let the friendly rivalry begin.",
        "The scoreboard has been waiting for you.", "Stretch those lucky fingers.");

    public static string Goodbye() => Any(
        "Your chair will miss you. Say undo to come back.", "Please leave some snacks behind. Say undo to come back.",
        "The board waves politely. Say undo to come back.");

    public static string NewRound() => Any(
        "Fresh round, fresh excuses.", "Everything can change now. Probably.", "Deep breaths, everybody.",
        "Shuffle, stretch and smile.", "This one is the lucky one.");

    public static string NewLeader(string name) => Any(
        $"{name} takes the lead! Hold on to your snacks.", $"Make way, please. {name} is in front!",
        $"And {name} zooms past, very politely!");

    public static string Winning(string name, string points) => Any(
        $"Ta-da! It's {name}, with {points}. Autographs after the game, please.",
        $"Drum roll, please! {name} is winning with {points}. The crown is being polished.",
        $"Oh la la, {name}! {points}, and the view from the top is lovely.",
        $"{name}, {name}, {name}! {points}. Somebody fetch a very small trophy.");

    public static string Losing(string name, string points) => Any(
        $"{name} has {points}, and is kindly letting everybody else go first.",
        $"It's {name}, with {points}. The best comebacks start exactly here.",
        $"{name} is taking the scenic route, with {points}. Lovely views down there.",
        $"{name} has {points}, and is saving all the luck for the grand finale.");

    public static string Tie() => Any("Rock, paper, scissors?", "The crown will need two sizes.", "Nobody blink.");

    public static string NoScores() => Any(
        "Nobody has scored yet, so everyone is winning. Congratulations, all!",
        "No scores yet. It's a beautiful, peaceful tie.");

    public static string Score(string name, string points) => Any(
        $"{name} scored {points}. Not that anyone is counting. Well, I am.",
        $"{name} scored {points}. A round of applause, please!",
        $"{name} scored {points}, and every single one was earned with style.");

    private static string Any(params string[] lines) => lines[Random.Shared.Next(lines.Length)];
}
