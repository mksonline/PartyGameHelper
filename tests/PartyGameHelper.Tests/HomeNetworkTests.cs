using PartyGameHelper.Core;
using PartyGameHelper.Server;
using PartyGameHelper.UI;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PartyGameHelper.Tests;

public class HomeNetworkTests
{
    [Theory]
    [InlineData("192.168.1.20", "http://192.168.1.20:5168/")]
    [InlineData(" http://192.168.1.20:5168/tv ", "http://192.168.1.20:5168/")]
    [InlineData("10.0.0.7:8080", "http://10.0.0.7:8080/")]
    [InlineData("172.31.4.5", "http://172.31.4.5:5168/")]
    public void Home_addresses_are_accepted(string typed, string expected) =>
        Assert.Equal(expected, HomeNetwork.Read(typed)?.ToString());

    [Theory]
    [InlineData("")]
    [InlineData("20")]
    [InlineData("192.168.276")]
    [InlineData("8.8.8.8")]
    [InlineData("172.32.0.1")]
    [InlineData("192.169.1.20")]
    [InlineData("example.com")]
    [InlineData("https://192.168.1.20")]
    [InlineData("192.168.1.20:99999")]
    [InlineData("192.168.1.20@8.8.8.8")]
    [InlineData("192.168.1.20:80:80")]
    public void Anything_else_is_refused(string typed) => Assert.Null(HomeNetwork.Read(typed));

    [Fact]
    public void The_server_shows_addresses_that_can_be_opened()
    {
        var message = StartMessage.Write(["http://0.0.0.0:5168"], ["192.168.1.20"]);
        Assert.Contains("http://localhost:5168", message);
        Assert.Contains("http://192.168.1.20:5168/tv", message);
        Assert.DoesNotContain("0.0.0.0", message);
    }

    [Fact]
    public void The_server_offers_no_phone_address_when_only_this_computer_can_connect() =>
        Assert.DoesNotContain("Phone:", StartMessage.Write(["http://localhost:5168"], ["192.168.1.20"]));

    [Fact]
    public async Task The_android_apps_connection_shows_the_game_and_gets_the_tvs_buttons()
    {
        await using var server = new WebApplicationFactory<Program>();
        server.UseKestrel(0);
        server.StartServer();
        using var http = HomeNetwork.Connect(server.ClientOptions.BaseAddress);
        Assert.True(await TvScreen.IsServerThereAsync(http));

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var page = await http.GetAsync("tv", stop.Token);
        var code = page.Headers.Location!.ToString().Split('/')[^1];
        using var tv = await http.GetAsync($"tv/{code}/events", HttpCompletionOption.ResponseHeadersRead, stop.Token);

        var screen = new TvScreen(http, code);
        await screen.ShowAsync(new ScreenUpdate("tambola", "4,8", null));
        Assert.Equal(TvState.Connected, screen.State);

        var pressed = new TaskCompletionSource<string>();
        _ = screen.ListenAsync(id => { pressed.TrySetResult(id); return Task.CompletedTask; }, stop.Token);
        while (!pressed.Task.IsCompleted)
        {
            (await http.PostAsync($"api/screens/{code}/commands/pick-next", null, stop.Token)).Dispose();
            await Task.Delay(20, stop.Token);
        }

        Assert.Equal("pick-next", await pressed.Task);
        await stop.CancelAsync();
    }
}
