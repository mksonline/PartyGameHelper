using System.Net;
using System.Net.Http.Json;
using PartyGameHelper.Core;

namespace PartyGameHelper.UI;

public enum TvState { Connected, NotAnswering, UnknownCode }

/// <summary>A TV that has the /tv page open and is known by the code it shows.</summary>
public sealed class TvScreen(HttpClient server, string code) : IGameScreen
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(4);

    public string Code { get; } = code.Trim().ToUpperInvariant();

    public TvState State { get; private set; } = TvState.NotAnswering;

    public async Task<bool> ShowAsync(ScreenUpdate update)
    {
        using var timeout = new CancellationTokenSource(Patience);
        try
        {
            using var response = await server.PutAsJsonAsync($"api/screens/{Uri.EscapeDataString(Code)}", update, timeout.Token);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                State = TvState.UnknownCode;
                return false;
            }

            var status = response.IsSuccessStatusCode
                ? await response.Content.ReadFromJsonAsync<ScreenStatus>(timeout.Token)
                : null;
            State = status is { Watching: true } ? TvState.Connected : TvState.NotAnswering;
            return status is { Watching: true, Speaks: true };
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            State = TvState.NotAnswering;
            return false;
        }
    }

    /// <summary>False when this copy of the app was opened without the game server.</summary>
    public static async Task<bool> IsServerThereAsync(HttpClient server)
    {
        using var timeout = new CancellationTokenSource(Patience);
        try
        {
            using var response = await server.GetAsync("api/screens", timeout.Token);
            return response.StatusCode == HttpStatusCode.NoContent;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            return false;
        }
    }
}
