using SambarreyDart.Cast;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Cloud.Auth;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.DevHost;
using SambarreyDart.Presentation.Audio;
using SambarreyDart.Presentation.Device;
using SambarreyDart.Presentation.Scoreboard;
using SambarreyDart.Presentation.Services;
using SambarreyDart.Presentation.Settings;
using SambarreyDart.Ui;
using SambarreyDart.Ui.Services;

// Options : --empty (base vide, premier lancement), --phone (rôle téléphone), --tv (télé connectée),
// --route <écran> (écran ouvert au démarrage), --match <id> (partie affichée), --urls http://localhost:5100.
var builder = WebApplication.CreateBuilder(args);
var empty = args.Contains("--empty");

builder.WebHost.UseStaticWebAssets();
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.Services.AddRazorComponents().AddInteractiveServerComponents(options => options.DetailedErrors = true);
builder.Services.AddSambarreyUi(DartDatabase.OpenInMemory);
builder.Services.AddSingleton<IKeyValueStore, InMemoryKeyValueStore>();
builder.Services.AddSingleton<ISoundPlayer, SilentSoundPlayer>();
builder.Services.AddSingleton<ISpeechSynthesizer, SilentSpeech>();
builder.Services.AddSingleton<IFileExchange, TempFileExchange>();
builder.Services.AddSingleton<ITokenStore, InMemoryTokenStore>();
builder.Services.AddSingleton<IDeviceInfoProvider>(new FixedDevice(args.Contains("--phone") ? 390 : 768));
// Jamais le vrai classement en ligne depuis un poste de développement.
builder.Services.AddSingleton<ILeaderboardPublisher, DemoLeaderboard>();
builder.Services.AddSingleton<ICastDeviceDiscovery, DemoDiscovery>();
builder.Services.AddSingleton<ICastClient, DemoCastClient>();
if (args.Contains("--tv")) builder.Services.AddSingleton<ICastScoreboard, ConnectedTv>();

var app = builder.Build();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

if (!empty) await DemoData.SeedAsync(app.Services.GetRequiredService<DartRepository>());

var route = Array.IndexOf(args, "--route");
if (route >= 0)
{
    // Les parties en cours de démonstration portent les identifiants 17 à 20 (Killer duo, Killer, Cricket, 501),
    // puis 21 à 28 : 501 duo, Cricket duo, Killer compétitif, tirage du Killer, 501, Cricket et Killer à huit,
    // 301 à un double 20 de la victoire.
    var match = Array.IndexOf(args, "--match");
    await app.Services.GetRequiredService<INavigationService>().GoToAsync(
        args[route + 1],
        new Dictionary<string, object> { [Routes.Parameters.MatchId] = match >= 0 ? long.Parse(args[match + 1]) : 20L });
}

app.Run();
