namespace PartyGameHelper.Core;

/// <summary>Keeps the last session of each game on the device.</summary>
public interface ISessionStore
{
    Task<string?> LoadAsync(string gameId);

    Task SaveAsync(string gameId, string state);
}

/// <summary>Speaks through the speakers of the device that the host is holding.</summary>
public interface IAnnouncer
{
    /// <summary>True when the device made no sound for the last words it was given, for example because its voice is stuck.</summary>
    bool IsSilent => false;

    /// <summary>Completes when the words have been spoken or were cut short by newer ones.</summary>
    Task SpeakAsync(string words);

    /// <summary>The same after a cartoon sound and a word in a cartoon voice, where the device can make them.</summary>
    Task SpeakAsync(string words, Reaction reaction) => SpeakAsync(words);

    /// <summary>Cuts short what is being spoken, if anything.</summary>
    Task StopAsync();
}

/// <summary>Closes the whole app. Only registered where that is possible, which a browser page isn't.</summary>
public interface IAppCloser
{
    void Close();
}

/// <summary>What a second screen, such as a TV, needs in order to show the game.</summary>
/// <param name="State">The session as saved text, or null when no session is open.</param>
/// <param name="Announcement">Words to speak, null for none, or empty to cut off the words being spoken.</param>
/// <param name="Commands">Ids of the commands that can run now, for a screen that has buttons.</param>
/// <param name="Question">The question waiting for a yes or a no, or null.</param>
/// <param name="Reaction">The cartoon reaction to show, and to play before the announcement unless that is null. Null for none.</param>
/// <param name="Scene">The picture to show on the board, or null.</param>
public sealed record ScreenUpdate(string GameId, string? State, string? Announcement,
    IReadOnlyList<string>? Commands = null, string? Question = null, Reaction? Reaction = null, string? Scene = null);

/// <summary>The server's answer when the phone sends an update.</summary>
/// <param name="Watching">True when a TV is showing this screen.</param>
/// <param name="Speaks">True when that TV speaks the announcements itself.</param>
public sealed record ScreenStatus(bool Watching, bool Speaks);

/// <summary>A second screen that follows the game. Each way of reaching a TV implements this.</summary>
public interface IGameScreen
{
    /// <summary>Shows the update. Returns true if the screen speaks the announcement itself.</summary>
    Task<bool> ShowAsync(ScreenUpdate update);

    /// <summary>Passes on the id of each command chosen on the screen, until told to stop.</summary>
    Task ListenAsync(Func<string, Task> onCommand, CancellationToken stop) => Task.CompletedTask;
}
