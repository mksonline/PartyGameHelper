namespace PartyGameHelper.Core;

public enum CommandResult
{
    Done,

    /// <summary>The words were a question, and the answer is being spoken.</summary>
    Answered,

    /// <summary>The command has a question first. Run "yes" or "no" to answer it.</summary>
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
    private CancellationTokenSource? _reading;
    private CancellationTokenSource? _showing;
    private CancellationTokenSource? _utterance;
    private CancellationTokenSource? _screenListening;
    private readonly CartoonCast _cast = new();
    private int _speaking;
    private bool _screenSpeaks;
    private int _changes;

    public IReadOnlyList<IGame> Games { get; } = games.ToList();

    /// <summary>The game that commands apply to.</summary>
    public IGame Game { get; private set; } = games.First();

    /// <summary>With no session open: true on the start screen of <see cref="Game"/>, false on the page with all games.</summary>
    public bool IsChosen { get; private set; }

    /// <summary>The session being played, or null on the home screen.</summary>
    public IGameSession? Session { get; private set; }

    /// <summary>The command waiting for a yes or a no, or null.</summary>
    public GameCommand? Asking { get; private set; }

    /// <summary>True when the last save failed, so the session would not survive closing the app.</summary>
    public bool SaveFailed { get; private set; }

    /// <summary>True while the app is speaking. Voice listening should pause so it doesn't hear itself.</summary>
    public bool IsSpeaking => _speaking > 0;

    /// <summary>True when the sound is on, but this device made no sound when it last had something to say.</summary>
    public bool CantSpeak => !Muted && !_screenSpeaks && announcer.IsSilent;

    /// <summary>True while a long answer is being read out, including the pauses in it.</summary>
    public bool IsReading => _reading is not null;

    /// <summary>The picture that goes with the answer being spoken, or null.</summary>
    public string? Scene { get; private set; }

    /// <summary>The cartoon reaction to what happened last, or null. A new one is a new object, even when it looks the same.</summary>
    public Reaction? Reaction { get; private set; }

    /// <summary>How long a picture stays at least, for a short answer or with the sound off.</summary>
    public TimeSpan LeastSceneTime { get; init; } = TimeSpan.FromSeconds(8);

    /// <summary>
    /// Awaited between the parts of a long answer. Voice listening uses it to give the person time to say "stop".
    /// </summary>
    public Func<CancellationToken, Task>? BetweenParts { get; set; }

    /// <summary>
    /// Awaited after a spoken change, such as a score, has been saved and before the reply. Voice listening uses it to hear
    /// what the person says next. Returns false for no reply.
    /// </summary>
    public Func<Task<bool>>? BeforeReply { get; set; }

    /// <summary>True for no sound. While the app is in use, change it with <see cref="SetMutedAsync"/>.</summary>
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

    /// <summary>Makes commands apply to another game. Ignored while a session is open.</summary>
    public void Select(IGame game)
    {
        if (Session is not null || game == Game)
            return;

        // A question about one game must not be answered for another.
        Asking = null;
        Game = game;
    }

    /// <summary>Every command that can run right now.</summary>
    public IReadOnlyList<GameCommand> Commands
    {
        get
        {
            var commands = new List<GameCommand>();
            if (IsReading || Scene is not null)
                commands.Add(PlatformCommands.Stop);
            if (Asking is not null)
                commands.AddRange([PlatformCommands.Yes, PlatformCommands.No]);

            if (Session is null)
            {
                if (IsChosen)
                    commands.Add(PlatformCommands.AllGames);
                else
                    commands.AddRange(Games.Select(PlatformCommands.Choose));
                if (LastSession(Game) is not null)
                    commands.Add(PlatformCommands.OpenLast);
            }
            else
            {
                commands.AddRange(Session.Commands);
                commands.Add(PlatformCommands.Exit);
                if (Session.HasProgress)
                    commands.Add(PlatformCommands.Reset);
            }

            commands.Add(PlatformCommands.StartNew);
            // Another game can also be named on a start screen.
            if (Session is null && IsChosen)
                commands.AddRange(Games.Select(PlatformCommands.Choose));
            return commands;
        }
    }

    /// <summary>The command that the words ask for, or null. Runs nothing.</summary>
    public GameCommand? CommandIn(string words)
    {
        var names = PlatformCommands.Names(Game);
        var commands = Commands;
        return Speech.SaysMissed(words) ? null : Speech.Readings(words, names).Select(r => PhraseMatcher.Match(r, names, commands)).FirstOrDefault(c => c is not null);
    }

    /// <summary>
    /// Runs the command, or answers the question, in the words. In-app listening calls this. People word things in their
    /// own way, so each step tries every reading of the sentence.
    /// </summary>
    public async Task<CommandOutcome> HearAsync(string words)
    {
        var names = PlatformCommands.Names(Game);
        var readings = Speech.Readings(words, names);
        if (CommandIn(words) is { } command)
            return await RunAsync(command.Id);

        if (Asking is not null && Speech.YesOrNo(words) is { } yes)
            return await RunAsync(yes ? PlatformCommands.Yes.Id : PlatformCommands.No.Id);

        // On the home screen, "start Tambola" and "Tambola, start new session" also work while another game is chosen.
        if (Session is null)
        {
            foreach (var game in Games.Where(g => g != Game))
            {
                var called = PlatformCommands.Names(game);
                foreach (var reading in Speech.Readings(words, called))
                {
                    if (PhraseMatcher.Match(reading, called, [PlatformCommands.OpenLast, PlatformCommands.StartNew]) is not { } start)
                        continue;

                    Select(game);
                    return await RunAsync(start.Id);
                }
            }
        }

        foreach (var reading in readings)
        {
            if (Session is not null && await ChangeAsync(session => session.Hear(reading), BeforeReply) is not null)
                return new(CommandResult.Done);
            if (Session?.Answer(reading) is not { Count: > 0 } answer)
                continue;

            // Not awaited, because a long answer takes minutes.
            _ = ReadAsync(answer, Session.SceneFor(reading), Session.TakeMoment());
            return new(CommandResult.Answered);
        }

        return new(CommandResult.NotAvailable);
    }

    /// <summary>
    /// Runs a command by id and says out loud what happened. Buttons, voice and Matter all come through here.
    /// A command with a question waits in <see cref="Asking"/> until "yes" or "no" is run.
    /// </summary>
    public async Task<CommandOutcome> RunAsync(string commandId)
    {
        CommandOutcome outcome;
        string? announcement;
        Moment? moment = null;

        await _oneAtATime.WaitAsync();
        try
        {
            var command = Commands.FirstOrDefault(c => c.Id == commandId);
            if (command is null)
                return new(CommandResult.NotAvailable);

            // Asking for anything else drops the question, so a late "yes" can't answer it.
            StopReading();
            _changes++;
            var asked = Asking;
            Asking = null;

            if (command == PlatformCommands.Stop)
            {
                // Speaking anything cuts off what was being said, here and on the TV.
                announcement = "Okay.";
                outcome = new(CommandResult.Done, command);
            }
            else if (command == PlatformCommands.No)
            {
                announcement = "Okay, carrying on.";
                outcome = new(CommandResult.Done, command);
            }
            else if (command != PlatformCommands.Yes && MustAsk(command))
            {
                Asking = command;
                announcement = command.Question;
                outcome = new(CommandResult.NeedsConfirmation, command);
            }
            else
            {
                command = command == PlatformCommands.Yes ? asked! : command;
                (announcement, moment) = Carry(command);
                outcome = new(CommandResult.Done, command);
                if (Session is not null)
                    await SaveAsync(Session);
            }
        }
        finally
        {
            _oneAtATime.Release();
        }

        Changed?.Invoke();
        await PresentAsync(announcement, moment);
        return outcome;
    }

    /// <summary>Saves who won what, from spoken or typed words. Returns the reply, or null when no game keeps score.</summary>
    public Task<string?> RecordWinAsync(IReadOnlyList<string> guesses) =>
        ChangeAsync(session => (session as IScoreKeeper)?.RecordWin(guesses));

    public Task<string?> CorrectWinAsync(string win, string words) => ChangeAsync(session => (session as IScoreKeeper)?.CorrectWin(win, words));

    public Task<string?> RemoveWinAsync(string win) => ChangeAsync(session => (session as IScoreKeeper)?.RemoveWin(win));

    /// <summary>
    /// Changes the open session in a way that no command covers, such as filling in a score, then saves and
    /// speaks like a command does.
    /// </summary>
    /// <param name="change">Returns the words to speak, or null when it changed nothing.</param>
    public Task<string?> ChangeAsync(Func<IGameSession, string?> change) => ChangeAsync(change, null);

    private async Task<string?> ChangeAsync(Func<IGameSession, string?> change, Func<Task<bool>>? beforeReply)
    {
        int mine;
        string? announcement;
        Moment? moment;
        await _oneAtATime.WaitAsync();
        try
        {
            if (Session is null || (announcement = change(Session)) is null)
                return null;

            moment = Session.TakeMoment();
            StopReading();
            Asking = null;
            mine = ++_changes;
            await SaveAsync(Session);
        }
        finally
        {
            _oneAtATime.Release();
        }

        Changed?.Invoke();
        // A button pressed in the meantime has its own reply, and this one would cut it off.
        var reply = beforeReply is null || Muted || (await beforeReply() && mine == _changes);
        await PresentAsync(reply ? announcement : null, reply ? moment : null);
        return announcement;
    }

    /// <summary>Turns the sound off or on. Turning it off also cuts short what is being spoken.</summary>
    public async Task SetMutedAsync(bool muted)
    {
        Muted = muted;
        if (muted)
            await HushAsync();
        Changed?.Invoke();
    }

    /// <summary>
    /// What a phone's back button or gesture does: closes the question, asks to leave the game, or goes back to the page
    /// with all games. Returns false on that page, where back leaves the app.
    /// </summary>
    public async Task<bool> BackAsync()
    {
        var command = Asking is not null ? PlatformCommands.No
            : Session is not null ? PlatformCommands.Exit
            : IsChosen ? PlatformCommands.AllGames
            : null;
        if (command is null)
            return false;

        await RunAsync(command.Id);
        return true;
    }

    /// <summary>Stops speaking, here and on the TV, so that a person can be heard.</summary>
    public async Task HushAsync()
    {
        StopReading();
        _utterance?.Cancel();

        // Not awaited, because a TV that has gone would keep the person waiting.
        if (_screenSpeaks)
            _ = ShowOnScreenAsync("", null);
        try
        {
            await announcer.StopAsync();
        }
        catch (Exception)
        {
            // Listening still works over the end of a sentence.
        }
    }

    private bool MustAsk(GameCommand command) =>
        command.Question is not null
        && (!command.AskOnlyIfProgressIsLost || (Session ?? LastSession(Game)) is { HasProgress: true, IsOver: false });

    /// <summary>Carries out a command and returns the words to speak, and the moment that it makes.</summary>
    private (string? Words, Moment? Moment) Carry(GameCommand command)
    {
        if (command == PlatformCommands.OpenLast)
        {
            Session = LastSession(Game);
            return ($"Opening the last session. {Session!.Summary}.", new(MomentKind.Welcome));
        }

        if (command == PlatformCommands.StartNew)
        {
            Session = Game.NewSession();
            return ($"Starting a new session of {Game.Name}.", new(MomentKind.Start));
        }

        if (command == PlatformCommands.Reset)
        {
            Session = Session!.AfterReset() ?? Game.NewSession();
            return ("The game is reset.", new(MomentKind.Start));
        }

        if (command == PlatformCommands.Exit)
        {
            Session = null;
            IsChosen = false;
            return ($"Exiting {Game.Name}.", new(MomentKind.Goodbye));
        }

        if (command == PlatformCommands.AllGames)
        {
            IsChosen = false;
            return ("All games.", null);
        }

        if (Session is null && Games.FirstOrDefault(g => PlatformCommands.Choose(g).Id == command.Id) is { } chosen)
        {
            Select(chosen);
            IsChosen = true;
            return ($"{chosen.Name}. Say {(LastSession(chosen) is null ? "" : "open last session, or ")}start new session.", null);
        }

        var words = Session!.Run(command.Id);
        return (words, Session.TakeMoment());
    }

    public async Task ConnectScreenAsync(IGameScreen? screen)
    {
        _screenListening?.Cancel();
        _screenListening = null;
        Screen = screen;
        Changed?.Invoke();
        await PresentAsync(null);

        if (screen is not null && screen == Screen)
        {
            var listening = _screenListening = new CancellationTokenSource();
            _ = screen.ListenAsync(RunAsync, listening.Token);
        }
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

    private async Task ReadAsync(IReadOnlyList<string> parts, string? scene, Moment? moment)
    {
        StopReading();
        var mine = new CancellationTokenSource();
        if (parts.Count > 1)
            _reading = mine;
        var least = Task.CompletedTask;
        if (scene is not null)
        {
            (Scene, _showing) = (scene, mine);
            least = Task.Delay(LeastSceneTime, mine.Token);
        }

        try
        {
            // With the sound off, there may still be a picture to show.
            for (var i = 0; i < parts.Count && (!Muted || (i == 0 && scene is not null)); i++)
            {
                if (i > 0 && BetweenParts is { } pause)
                    await pause(mine.Token);
                mine.Token.ThrowIfCancellationRequested();
                await await PresentAsync(parts[i], i == 0 ? moment : null, mine.Token);
                mine.Token.ThrowIfCancellationRequested();
            }

            await least;
        }
        catch (OperationCanceledException)
        {
            // The person asked for something else.
        }
        finally
        {
            if (_reading == mine)
                _reading = null;
            if (_showing == mine)
            {
                (Scene, _showing) = (null, null);
                await PresentAsync(null);
            }

            Changed?.Invoke();
        }
    }

    private void StopReading()
    {
        _reading?.Cancel();
        _reading = null;
        _showing?.Cancel();
        (Scene, _showing) = (null, null);
    }

    /// <summary>Updates the TV and starts speaking. The inner task ends when the speaking does.</summary>
    private async Task<Task> PresentAsync(string? announcement, Moment? moment = null, CancellationToken stop = default)
    {
        var words = Muted ? null : announcement;
        var reaction = moment is null ? null : _cast.React(moment);
        if (!ReferenceEquals(reaction, Reaction))
        {
            Reaction = reaction;
            Changed?.Invoke();
        }

        _screenSpeaks = await ShowOnScreenAsync(words, reaction);
        stop.ThrowIfCancellationRequested();
        return words is null ? Task.CompletedTask : SpeakAsync(words, _screenSpeaks, reaction);
    }

    /// <summary>Returns true if the TV speaks the words.</summary>
    private async Task<bool> ShowOnScreenAsync(string? words, Reaction? reaction) =>
        Screen is { } screen && await screen.ShowAsync(new(
            Game.Id, Session?.Save(), words, [.. Commands.Select(c => c.Id)], Asking?.Question, reaction, Scene));

    private async Task SpeakAsync(string words, bool onScreen, Reaction? reaction)
    {
        _utterance?.Cancel();
        var mine = _utterance = new CancellationTokenSource();
        _speaking++;
        Changed?.Invoke();
        try
        {
            // The TV doesn't report when it has finished, so allow about as long as the words take.
            await (onScreen ? Task.Delay(TimeToSay(words, reaction), mine.Token)
                : reaction is not null ? announcer.SpeakAsync(words, reaction)
                : announcer.SpeakAsync(words));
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

    /// <summary>Digits are short to write but long to say.</summary>
    private static TimeSpan TimeToSay(string words, Reaction? reaction)
    {
        var numbers = words.Split(' ').Count(w => w.Any(char.IsDigit));
        var first = reaction is null ? 0 : 900 + reaction.Words.Length * 100;
        return TimeSpan.FromMilliseconds(first + 1000 + numbers * 800 + words.Count(c => !char.IsDigit(c)) * 80);
    }
}
