using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using PartyGameHelper.Core;
using PartyGameHelper.Server.Tv;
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
