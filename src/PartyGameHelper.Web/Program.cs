using PartyGameHelper.Core;
using PartyGameHelper.Games.ScoreBoard;
using PartyGameHelper.Games.Tambola;
using PartyGameHelper.UI;
using PartyGameHelper.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");

builder.Services.AddScoped(_ => new GameServer(new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) }));
builder.Services.AddScoped<ISessionStore, BrowserSessionStore>();
builder.Services.AddScoped<IAnnouncer, BrowserAnnouncer>();
builder.Services.AddScoped<IVoiceInput, BrowserVoiceInput>();
builder.Services.AddScoped<GameHost>();
builder.Services.AddScoped<VoiceControl>();

// Every game the platform offers. Add new games here and in PartyGameHelper.Server/Program.cs.
builder.Services.AddSingleton<IGame, TambolaGame>();
builder.Services.AddSingleton<IGame, ScoreBoardGame>();

await builder.Build().RunAsync();
