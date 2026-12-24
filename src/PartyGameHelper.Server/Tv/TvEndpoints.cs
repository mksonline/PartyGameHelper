using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using PartyGameHelper.UI;
using PartyGameHelper.Core;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Http.HttpResults;

namespace PartyGameHelper.Server.Tv;

/// <summary>What the TV page receives: a drawn board, words to speak, and what its buttons need.</summary>
/// <param name="Game">Id of the game that is being played or chosen.</param>
/// <param name="Html">The board, or empty when no session is open.</param>
/// <param name="Commands">Ids of the commands that can run now.</param>
/// <param name="Question">The question waiting for a yes or a no, or null.</param>
/// <param name="Wins">Who won what, oldest first, or null when the game doesn't keep winners.</param>
/// <param name="Reaction">The cartoon sound and word to play before the words, or null.</param>
/// <param name="Burst">The picture of that reaction, or empty.</param>
public sealed record TvEvent(string Game, string Html, string? Words, IReadOnlyList<string> Commands, string? Question,
    IReadOnlyList<string>? Wins, Reaction? Reaction, string Burst);

/// <summary>
/// The TV page and the calls around it. The server draws the board and streams it to the TV as
/// ordinary HTML, because TV browsers are too old and too slow to be trusted with the full app.
/// </summary>
public static class TvEndpoints
{
    private const int MaxStateLength = 10_000;
    private const int MaxCommands = 30;
    private const int MaxIdLength = 40;
    private static readonly TimeSpan PingEvery = TimeSpan.FromSeconds(15);

    public static void MapTv(this WebApplication app)
    {
        // Lets the app find out whether this server is there.
        app.MapGet("/api/screens", () => TypedResults.NoContent());
        app.MapPut("/api/screens/{code}", Send);
        app.MapGet("/api/screens/{code}/commands", Listen);
        app.MapPost("/api/screens/{code}/commands/{id}", Press);

        app.MapGet("/tv", (ScreenRegistry screens) => screens.Create() is { } screen
            ? Results.Redirect($"/tv/{screen.Code}")
            : Results.Text("Too many TVs are connected. Try again later.", statusCode: StatusCodes.Status503ServiceUnavailable));
        app.MapGet("/tv/{code}", (string code, ScreenRegistry screens) => screens.Find(code) is { } screen
            ? Results.Extensions.Tv(screen.Code)
            : Results.Redirect("/tv"));
        app.MapGet("/tv/{code}/events", Events);
    }

    private static IResult Tv(this IResultExtensions _, string code) =>
        new RazorComponentResult<TvPage>(new { Code = code });

    private static Results<Ok<ScreenStatus>, NotFound, BadRequest> Send(
        string code, ScreenUpdate update, ScreenRegistry screens, IEnumerable<IGame> games)
    {
        if (screens.Find(code) is not { } screen)
            return TypedResults.NotFound();

        var game = games.FirstOrDefault(g => g.Id == update.GameId);
        var valid = game is not null
            && update.Announcement is null or { Length: <= 200 }
            && update.Question is null or { Length: <= 200 }
            && update.Scene is null or { Length: <= MaxIdLength }
            && update.Reaction is null or { Words.Length: <= MaxIdLength, Sound.Length: <= MaxIdLength, Character: >= 0, Pitch: >= 0 and <= 2, Rate: >= .5 and <= 2 }
            && (update.Commands is null || (update.Commands.Count <= MaxCommands && update.Commands.All(id => id is { Length: <= MaxIdLength })))
            && (update.State is null || (update.State.Length <= MaxStateLength && game?.Restore(update.State) is not null));

        return valid ? TypedResults.Ok(screen.Send(update)) : TypedResults.BadRequest();
    }

    /// <summary>A button was pressed on the TV. The phone decides whether the command can run.</summary>
    private static Results<NoContent, NotFound, Conflict, BadRequest> Press(string code, string id, ScreenRegistry screens)
    {
        if (screens.Find(code) is not { } screen)
            return TypedResults.NotFound();
        if (id.Length > MaxIdLength || !id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
            return TypedResults.BadRequest();

        return screen.Press(id) ? TypedResults.NoContent() : TypedResults.Conflict();
    }

    /// <summary>Streams the TV's button presses to the phone, one command id on each line.</summary>
    private static async Task Listen(string code, ScreenRegistry screens, HttpResponse response, CancellationToken stop)
    {
        if (screens.Find(code) is not { } screen)
        {
            response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        response.ContentType = "text/plain; charset=utf-8";
        response.Headers.CacheControl = "no-store";
        response.Headers["X-Accel-Buffering"] = "no"; // Stops nginx from holding lines back.
        using var listening = screen.Listen(out var presses);
        try
        {
            await response.WriteAsync("\n", stop);
            while (true)
                await response.WriteAsync(await NextAsync(presses, stop) + "\n", stop);
        }
        catch (OperationCanceledException)
        {
            // The phone has gone.
        }
    }

    /// <summary>The next item, or null when it is time for a ping, which keeps the connection open and notices a listener that has gone.</summary>
    private static async Task<T?> NextAsync<T>(ChannelReader<T> items, CancellationToken stop) where T : class
    {
        using var ping = CancellationTokenSource.CreateLinkedTokenSource(stop);
        ping.CancelAfter(PingEvery);
        try
        {
            return await items.ReadAsync(ping.Token);
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            return null;
        }
    }

    private static IResult Events(
        string code, bool? sound, ScreenRegistry screens, IEnumerable<IGame> games,
        IServiceProvider services, ILoggerFactory logs, HttpResponse response, CancellationToken stop)
    {
        if (screens.Find(code) is not { } screen)
            return TypedResults.NotFound();

        response.Headers["X-Accel-Buffering"] = "no"; // Stops nginx from holding events back.
        return TypedResults.ServerSentEvents(Stream(screen, sound == true, games, services, logs, stop));
    }

    private static async IAsyncEnumerable<SseItem<TvEvent?>> Stream(
        TvLink screen, bool speaks, IEnumerable<IGame> games, IServiceProvider services, ILoggerFactory logs,
        [EnumeratorCancellation] CancellationToken stop)
    {
        using var watching = screen.Watch(speaks, out var updates);
        await using var renderer = new HtmlRenderer(services, logs);

        // Nothing reaches the TV before the first event, so without this it would wait to know that it is connected.
        yield return new(null, "ping");
        while (!stop.IsCancellationRequested)
        {
            var update = await NextAsync(updates, stop);
            yield return update is null ? new(null, "ping") : new(await DescribeAsync(renderer, games, update), "board");
        }
    }

    private static async Task<TvEvent> DescribeAsync(HtmlRenderer renderer, IEnumerable<IGame> games, ScreenUpdate update)
    {
        var game = games.First(g => g.Id == update.GameId);
        var wins = update.State is null ? null : (game.Restore(update.State) as IScoreKeeper)?.Wins;
        return new(game.Id, await DrawAsync(renderer, game.BoardView, update), update.Announcement,
            update.Commands ?? [], update.Question, wins, update.Reaction,
            update is { Reaction: { } reaction, Scene: null } ? await RenderAsync(renderer, typeof(Burst), new() { [nameof(Burst.Reaction)] = reaction }) : "");
    }

    private static async Task<string> DrawAsync(HtmlRenderer renderer, Type board, ScreenUpdate update)
    {
        if (update.State is null)
            return "";

        var values = new Dictionary<string, object?> { ["State"] = update.State };
        if (update.Scene is not null && board.IsAssignableTo(typeof(ISceneBoard)))
            values[nameof(ISceneBoard.Scene)] = update.Scene;
        return await RenderAsync(renderer, board, values);
    }

    private static Task<string> RenderAsync(HtmlRenderer renderer, Type component, Dictionary<string, object?> values) =>
        renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync(component, ParameterView.FromDictionary(values))).ToHtmlString());
}
