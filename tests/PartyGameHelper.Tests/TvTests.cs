using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using PartyGameHelper.Core;
using PartyGameHelper.Server.Tv;
using PartyGameHelper.UI;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PartyGameHelper.Tests;

public class TvTests(WebApplicationFactory<Program> server) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _http = server.CreateClient(new() { AllowAutoRedirect = false });

    [Fact]
    public async Task The_tv_shows_what_the_phone_sends()
    {
        var code = await OpenTv();
        Assert.False((await Send(code, "4,8"))!.Watching);

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await using var tv = Watch(code, sound: true, stop.Token);

        // The board sent before the TV connected arrives first, without repeating the words.
        var first = await Next(tv);
        Assert.Contains("aria-label=\"Current number 8\"", first.Html);
        Assert.Null(first.Words);

        var status = await Send(code, "4,8,15");
        Assert.True(status!.Watching);
        Assert.True(status.Speaks);
        var second = await Next(tv);
        Assert.Contains("aria-label=\"Current number 15\"", second.Html);
        Assert.Equal("hello", second.Words);

        await Send(code, null);
        Assert.Equal("", (await Next(tv)).Html);
    }

    [Fact]
    public async Task An_unknown_code_is_refused_and_a_stale_tv_page_gets_a_new_one()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Put("ZZZZZ", "1")).StatusCode);
        Assert.Equal("/tv", (await _http.GetAsync("/tv/ZZZZZ")).Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("tambola", "91")]
    [InlineData("tambola", "<script>")]
    [InlineData("chess", "1")]
    [InlineData("chess", null)]
    public async Task Invalid_updates_are_refused(string game, string? state)
    {
        var code = await OpenTv();
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(code, state, game)).StatusCode);
    }

    [Fact]
    public async Task The_tv_gets_what_its_buttons_need()
    {
        var code = await OpenTv();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await _http.PutAsJsonAsync($"/api/screens/{code}",
            new ScreenUpdate("tambola", "4\nSeema completed first row", null, ["yes", "no"], "Do you want to reset this game?"));

        await using var tv = Watch(code, sound: false, stop.Token);
        var shown = await Next(tv);
        Assert.Equal(["yes", "no"], shown.Commands);
        Assert.Equal("Do you want to reset this game?", shown.Question);
        Assert.Equal(["Seema completed first row"], shown.Wins);
        Assert.Equal("tambola", shown.Game);

        await Put(code, "1\nPrasun|5", "score-board");
        var scores = await Next(tv);
        Assert.Equal("score-board", scores.Game);
        Assert.Null(scores.Wins);
        Assert.Contains("Prasun leads", scores.Html);
        Assert.DoesNotContain("<button", scores.Html);

        await _http.PutAsJsonAsync($"/api/screens/{code}", new ScreenUpdate("score-board", "1\nPrasun|5\nSeema|1", null, Scene: "podium"));
        Assert.Contains("Prasun winning, Seema losing", (await Next(tv)).Html);

        var reaction = new CartoonCast().React(new(MomentKind.Good, 1));
        await _http.PutAsJsonAsync($"/api/screens/{code}", new ScreenUpdate("score-board", "1\nPrasun|5", "Prasun, 5 in round 1.", Reaction: reaction));
        var reacting = await Next(tv);
        Assert.Equal(reaction, reacting.Reaction);
        Assert.Contains(reaction.Words, reacting.Burst);

        // A TV that connects again must not play the reaction again.
        await using var again = Watch(code, sound: false, stop.Token);
        var caughtUp = await Next(again);
        Assert.Null(caughtUp.Reaction);
        Assert.Equal("", caughtUp.Burst);

        var tooLong = reaction with { Words = new('a', 41) };
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.PutAsJsonAsync($"/api/screens/{code}", new ScreenUpdate("score-board", null, null, Reaction: tooLong))).StatusCode);
    }

    [Fact]
    public async Task A_button_on_the_tv_reaches_only_the_phone_that_connected_last()
    {
        var code = await OpenTv();
        Assert.Equal(HttpStatusCode.Conflict, (await Press(code, "pick-next")).StatusCode);

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var earlier = new List<string>();
        var first = new TvScreen(_http, code).ListenAsync(id => { earlier.Add(id); return Task.CompletedTask; }, stop.Token);
        while ((await Press(code, "reset")).StatusCode != HttpStatusCode.NoContent)
            await Task.Delay(20, stop.Token);
        while (earlier.Count == 0)
            await Task.Delay(20, stop.Token);

        using var second = await _http.GetAsync($"/api/screens/{code}/commands", HttpCompletionOption.ResponseHeadersRead, stop.Token);
        using var lines = new StreamReader(await second.Content.ReadAsStreamAsync(stop.Token));
        Assert.Equal("", await lines.ReadLineAsync(stop.Token));
        await Press(code, "pick-next");
        Assert.Equal("pick-next", await lines.ReadLineAsync(stop.Token));
        Assert.Equal(["reset"], earlier);

        await stop.CancelAsync();
        await first;
    }

    [Fact]
    public async Task Odd_commands_and_unknown_codes_are_refused()
    {
        var code = await OpenTv();
        Assert.Equal(HttpStatusCode.BadRequest, (await Press(code, "a%0Ab")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Press("ZZZZZ", "pick-next")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/screens/ZZZZZ/commands")).StatusCode);
    }

    [Fact]
    public async Task The_phone_listens_again_when_the_connection_goes_quiet()
    {
        // A phone that slept can hold a connection that the server has long forgotten.
        var server = new SilentServer();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var tv = new TvScreen(new HttpClient(server) { BaseAddress = new("http://tv.test/") }, "ABCDE") { LongestSilence = TimeSpan.FromMilliseconds(50) };
        var listening = tv.ListenAsync(_ => Task.CompletedTask, stop.Token);
        while (server.Connections < 2 && !stop.IsCancellationRequested)
            await Task.Delay(20);

        Assert.True(server.Connections >= 2);
        await stop.CancelAsync();
        await listening;
    }

    [Fact]
    public async Task A_tv_that_stopped_answering_holds_up_the_game_only_once()
    {
        var tv = new TvScreen(new HttpClient(new HangingServer()) { BaseAddress = new("http://tv.test/") }, "ABCDE")
            { Patience = TimeSpan.FromMilliseconds(600), PatienceAfterFailure = TimeSpan.FromMilliseconds(50) };
        var update = new ScreenUpdate("tambola", "4", "hello");
        Assert.False(await tv.ShowAsync(update));
        Assert.Equal(TvState.NotAnswering, tv.State);

        var again = System.Diagnostics.Stopwatch.StartNew();
        Assert.False(await tv.ShowAsync(update));
        Assert.True(again.ElapsedMilliseconds < 500, $"Took {again.ElapsedMilliseconds} ms");
    }

    private sealed class SilentServer : HttpMessageHandler
    {
        public int Connections { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            Connections++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new System.IO.Pipelines.Pipe().Reader.AsStream()) });
        }
    }

    private sealed class HangingServer : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            await Task.Delay(Timeout.Infinite, stop);
            throw new InvalidOperationException();
        }
    }

    private Task<HttpResponseMessage> Press(string code, string id) => _http.PostAsync($"/api/screens/{code}/commands/{id}", null);

    private async Task<string> OpenTv()
    {
        var page = (await _http.GetAsync("/tv")).Headers.Location!.ToString();
        var code = page.Split('/')[^1];
        Assert.Contains($"data-code=\"{code}\"", await _http.GetStringAsync(page));
        return code;
    }

    private Task<HttpResponseMessage> Put(string code, string? state, string game = "tambola") =>
        _http.PutAsJsonAsync($"/api/screens/{code}", new ScreenUpdate(game, state, "hello"));

    private async Task<ScreenStatus?> Send(string code, string? state) =>
        await (await Put(code, state)).Content.ReadFromJsonAsync<ScreenStatus>();

    private async IAsyncEnumerator<TvEvent> Watch(string code, bool sound, CancellationToken stop)
    {
        await using var stream = await _http.GetStreamAsync($"/tv/{code}/events?sound={sound}", stop);
        await foreach (var item in SseParser.Create(stream).EnumerateAsync(stop))
        {
            if (item.EventType == "board")
                yield return System.Text.Json.JsonSerializer.Deserialize<TvEvent>(item.Data, System.Text.Json.JsonSerializerOptions.Web)!;
        }
    }

    private static async Task<TvEvent> Next(IAsyncEnumerator<TvEvent> tv)
    {
        Assert.True(await tv.MoveNextAsync());
        return tv.Current;
    }
}
