using PartyGameHelper.Core;
using PartyGameHelper.Games.ScoreBoard;
using PartyGameHelper.Games.Tambola;
using PartyGameHelper.Server;
using PartyGameHelper.Server.Tv;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
builder.Services.AddRazorComponents();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ScreenRegistry>();

// Every game the platform offers. Add new games here and in PartyGameHelper.Web/Program.cs.
builder.Services.AddSingleton<IGame, TambolaGame>();
builder.Services.AddSingleton<IGame, ScoreBoardGame>();

var app = builder.Build();
app.MapStaticAssets();
app.MapTv();
app.MapFallbackToFile("index.html");
app.Lifetime.ApplicationStarted.Register(() => Console.WriteLine(StartMessage.Write(app.Urls, StartMessage.HomeAddresses())));
app.Run();

public partial class Program;
