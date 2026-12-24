using PartyGameHelper.Core;
using PartyGameHelper.Games.ScoreBoard;
using PartyGameHelper.Games.Tambola;
using PartyGameHelper.UI;

namespace PartyGameHelper.Android;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.Services.AddMauiBlazorWebView();

        builder.Services.AddSingleton<GameServer, HomeGameServer>();
        builder.Services.AddSingleton<ISessionStore, DeviceSessionStore>();
        builder.Services.AddSingleton<PageSounds>();
        builder.Services.AddSingleton<BackButton>();
        builder.Services.AddSingleton<IAnnouncer, DeviceAnnouncer>();
        builder.Services.AddSingleton<IAppCloser, DeviceAppCloser>();
        builder.Services.AddSingleton<IVoiceInput, DeviceVoiceInput>();
        builder.Services.AddSingleton<GameHost>();
        builder.Services.AddSingleton<VoiceControl>();

        // Every game the platform offers. Add new games here too.
        builder.Services.AddSingleton<IGame, TambolaGame>();
        builder.Services.AddSingleton<IGame, ScoreBoardGame>();

        return builder.Build();
    }
}
