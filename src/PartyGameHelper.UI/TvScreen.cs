using System.Net;
using System.Net.Http.Json;
using PartyGameHelper.Core;

namespace PartyGameHelper.UI;

public enum TvState { Connected, NotAnswering, UnknownCode }

/// <summary>A TV that has the /tv page open and is known by the code it shows.</summary>
public sealed class TvScreen(HttpClient server, string code) : IGameScreen
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan BeforeListeningAgain = TimeSpan.FromSeconds(2);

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

    /// <summary>Follows the buttons pressed on the TV. Connects again when the connection drops, as it does when a phone sleeps.</summary>
    public async Task ListenAsync(Func<string, Task> onCommand, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var response = await server.GetAsync(
                    $"api/screens/{Uri.EscapeDataString(Code)}/commands", HttpCompletionOption.ResponseHeadersRead, stop);
                if (response.StatusCode == HttpStatusCode.NotFound)
                    return;

                if (response.IsSuccessStatusCode)
                {
                    using var lines = new StreamReader(await response.Content.ReadAsStreamAsync(stop));
                    while (await lines.ReadLineAsync(stop) is { } commandId)
                    {
                        // The server sends empty lines to keep the connection open.
                        if (commandId.Length > 0)
                            await onCommand(commandId);
                    }
                }
            }
            catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException)
            {
                // Tried again below.
            }

            await Task.Delay(BeforeListeningAgain, stop).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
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
