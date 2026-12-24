namespace PartyGameHelper.Core;

public enum CommandResult
{
    Done,

    /// <summary>A game in progress would be lost. Ask, then run the command again as confirmed.</summary>
    NeedsConfirmation,

    /// <summary>The command does not exist or cannot run right now.</summary>
    NotAvailable,
}

public sealed record CommandOutcome(CommandResult Result, GameCommand? Command = null);

/// <summary>
/// Hosts the games: runs commands, saves after every change, and keeps the TV and the speaker up to date.
/// It knows nothing about any particular game.
/// </summary>
public sealed class GameHost(IEnumerable<IGame> games, ISessionStore store, IAnnouncer announcer)
{
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private readonly Dictionary<string, IGameSession> _lastSessions = [];
    private int _speaking;

    public IReadOnlyList<IGame> Games { get; } = games.ToList();

    /// <summary>The game that commands apply to.</summary>
    public IGame Game { get; private set; } = games.First();

    /// <summary>The session being played, or null on the home screen.</summary>
    public IGameSession? Session { get; private set; }

    /// <summary>True when the last save failed, so the session would not survive closing the app.</summary>
    public bool SaveFailed { get; private set; }

    /// <summary>True while a number is being spoken. Voice listening should pause so it doesn't hear itself.</summary>
    public bool IsSpeaking => _speaking > 0;

    public bool Muted { get; set; }

    /// <summary>The TV that follows the game, if one is connected.</summary>
    public IGameScreen? Screen { get; private set; }

    /// <summary>Raised when anything above changes.</summary>
    public event Action? Changed;

    public async Task InitializeAsync()
    {
        foreach (var game in Games)
        {
            try
            {
                if (await store.LoadAsync(game.Id) is { } state && game.Restore(state) is { HasProgress: true } session)
                    _lastSessions[game.Id] = session;
            }
            catch (Exception)
            {
                // Storage can be blocked, for example in a private window. Play on without a saved session.
                SaveFailed = true;
            }
        }

        Changed?.Invoke();
    }

    public IGameSession? LastSession(IGame game) => _lastSessions.GetValueOrDefault(game.Id);

    /// <summary>Chooses a game on the home screen. Ignored while a session is open.</summary>
    public void Select(IGame game)
    {
        if (Session is null)
            Game = game;
    }

    /// <summary>Every command that can run right now.</summary>
    public IReadOnlyList<GameCommand> Commands
    {
        get
        {
            var commands = new List<GameCommand>();
            if (Session is null)
            {
                if (LastSession(Game) is not null)
                    commands.Add(PlatformCommands.OpenLast);
            }
            else
            {
                commands.AddRange(Session.Commands);
                if (Session.HasProgress)
                    commands.Add(PlatformCommands.Reset);
                commands.Add(PlatformCommands.Exit);
            }

            commands.Add(PlatformCommands.StartNew);
            return commands;
        }
    }

    /// <summary>Runs the command that the words ask for. In-app listening calls this.</summary>
    public Task<CommandOutcome> HearAsync(string words) =>
        PhraseMatcher.Match(words, [Game.Name, .. Game.NameMishearings], Commands) is { } command
            ? RunAsync(command.Id)
            : Task.FromResult(new CommandOutcome(CommandResult.NotAvailable));

    /// <summary>Runs a command by id. Buttons, voice and Matter all come through here.</summary>
    public async Task<CommandOutcome> RunAsync(string commandId, bool confirmed = false)
    {
        string? announcement = null;
        GameCommand? command;

        await _oneAtATime.WaitAsync();
        try
        {
            command = Commands.FirstOrDefault(c => c.Id == commandId);
            if (command is null)
                return new(CommandResult.NotAvailable);

            var atRisk = Session ?? LastSession(Game);
            if (command.ConfirmFirst && !confirmed && atRisk is { HasProgress: true, IsOver: false })
                return new(CommandResult.NeedsConfirmation, command);

            if (command == PlatformCommands.OpenLast)
                Session = LastSession(Game);
            else if (command == PlatformCommands.StartNew || command == PlatformCommands.Reset)
                Session = Game.NewSession();
            else if (command == PlatformCommands.Exit)
                Session = null;
            else
                announcement = Session!.Run(command.Id);

            if (Session is not null)
                await SaveAsync(Session);
        }
        finally
        {
            _oneAtATime.Release();
        }

        Changed?.Invoke();
        await PresentAsync(announcement);
        return new(CommandResult.Done, command);
    }

    public async Task ConnectScreenAsync(IGameScreen? screen)
    {
        Screen = screen;
        Changed?.Invoke();
        await PresentAsync(null);
    }

    private async Task SaveAsync(IGameSession session)
    {
        if (session.HasProgress)
            _lastSessions[Game.Id] = session;
        else
            _lastSessions.Remove(Game.Id);

        try
        {
            await store.SaveAsync(Game.Id, session.Save());
            SaveFailed = false;
        }
        catch (Exception)
        {
            SaveFailed = true;
        }
    }

    private async Task PresentAsync(string? announcement)
    {
        var words = Muted ? null : announcement;
        var screenSpeaks = false;

        if (Screen is { } screen)
            screenSpeaks = await screen.ShowAsync(new(Game.Id, Session?.Save(), words));

        if (words is not null)
            _ = SpeakAsync(words, screenSpeaks);
    }

    private async Task SpeakAsync(string words, bool onScreen)
    {
        _speaking++;
        Changed?.Invoke();
        try
        {
            // The TV doesn't report when it has finished, so allow about as long as the words take.
            await (onScreen ? Task.Delay(1000 + words.Length * 80) : announcer.SpeakAsync(words));
        }
        catch (Exception)
        {
            // A device without a voice still shows the number.
        }
        finally
        {
            _speaking--;
            Changed?.Invoke();
        }
    }
}
