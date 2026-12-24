using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using PartyGameHelper.Core;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Http.HttpResults;

namespace PartyGameHelper.Server.Tv;

/// <summary>What the TV page receives: a drawn board, and words to speak.</summary>
public sealed record TvEvent(string Html, string? Words);

/// <summary>
/// The TV page and the calls around it. The server draws the board and streams it to the TV as
/// ordinary HTML, because TV browsers are too old and too slow to be trusted with the full app.
/// </summary>
public static class TvEndpoints
{
    private const int MaxStateLength = 10_000;
    private static readonly TimeSpan PingEvery = TimeSpan.FromSeconds(15);

    public static void MapTv(this WebApplication app)
    {
        // Lets the app find out whether this server is there.
        app.MapGet("/api/screens", () => TypedResults.NoContent());
        app.MapPut("/api/screens/{code}", Send);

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
            && (update.State is null || (update.State.Length <= MaxStateLength && game?.Restore(update.State) is not null));

        return valid ? TypedResults.Ok(screen.Send(update)) : TypedResults.BadRequest();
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

        while (!stop.IsCancellationRequested)
        {
            ScreenUpdate? update = null;
            using (var ping = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                ping.CancelAfter(PingEvery);
                try
                {
                    update = await updates.ReadAsync(ping.Token);
                }
                catch (OperationCanceledException) when (!stop.IsCancellationRequested)
                {
                    // Nothing new. The ping below keeps the connection open and notices a TV that has gone.
                }
            }

            yield return update is null
                ? new(null, "ping")
                : new(new(await DrawAsync(renderer, games, update), update.Announcement), "board");
        }
    }

    private static async Task<string> DrawAsync(HtmlRenderer renderer, IEnumerable<IGame> games, ScreenUpdate update)
    {
        if (update.State is null)
            return "";

        var board = games.First(g => g.Id == update.GameId).BoardView;
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?> { ["State"] = update.State });
        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync(board, parameters)).ToHtmlString());
    }
}
