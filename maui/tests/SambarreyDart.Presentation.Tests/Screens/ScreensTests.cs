using Bunit;
using Microsoft.Extensions.DependencyInjection;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Audio;
using SambarreyDart.Presentation.Device;
using SambarreyDart.Presentation.Services;
using SambarreyDart.Presentation.Settings;
using SambarreyDart.Presentation.Tests.Setup;
using SambarreyDart.Ui;
using SambarreyDart.Ui.Components;
using SambarreyDart.Ui.Services;

namespace SambarreyDart.Presentation.Tests.Screens;

/// <summary>
/// L'app entière, avec ses vrais écrans et deux joueurs du même nom. Blazor refuse deux lignes de même clé, et l'app
/// restait figée : une liste ne doit jamais prendre un nom pour clé.
/// </summary>
public sealed class ScreensTests : BunitContext
{
    private static readonly string[] Tabs =
        [Routes.Setup, Routes.Players, Routes.History, Routes.Leaderboard, Routes.Training, Routes.Settings];

    private Navigator Navigator => Services.GetRequiredService<Navigator>();

    private DartRepository Repository => Services.GetRequiredService<DartRepository>();

    private IRenderedComponent<Root> Start()
    {
        var online = new RemoteLeaderboard(null, [Row("#FF0000", 9), Row("#00FF00", 7)]);
        Services.AddSambarreyUi(DartDatabase.OpenInMemory);
        Services.AddSingleton<IKeyValueStore, InMemoryKeyValueStore>();
        Services.AddSingleton<ISoundPlayer, NoSound>();
        Services.AddSingleton<ISpeechSynthesizer, NoVoice>();
        Services.AddSingleton<IFileExchange, NoFiles>();
        Services.AddSingleton<IDeviceInfoProvider>(new FakeDevice(768));
        Services.AddSingleton<ILeaderboardPublisher>(new FakeLeaderboard(new FetchResult(FetchStatus.Found, online)));
        return Render<Root>();
    }

    private static Dictionary<string, object?> Row(string color, long games) =>
        new() { ["name"] = "Zoé", ["avatarColorHex"] = color, ["gamesPlayed"] = games, ["totalWins"] = 1L };

    private static void AssertAlive(IRenderedComponent<Root> app) => Assert.Empty(app.FindAll(".crash"));

    [Fact]
    public async Task Le_premier_lancement_cree_les_deux_et_tous_les_onglets_s_ouvrent()
    {
        var app = Start();
        app.WaitForAssertion(() => Assert.Equal(2, app.FindAll(".setup-found-player").Count));

        await app.FindAll("button").Single(button => button.TextContent == "Créer les joueurs").ClickAsync(new());

        app.WaitForAssertion(() => Assert.Equal(2, app.FindAll(".setup-player").Count));
        foreach (var tab in Tabs)
        {
            await app.InvokeAsync(() => Navigator.GoToAsync(tab));
            app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll(".page")));
            AssertAlive(app);
        }
    }

    [Theory]
    [InlineData(GameType.X01_501)]
    [InlineData(GameType.X01Team)]
    [InlineData(GameType.Cricket)]
    [InlineData(GameType.CricketTeam)]
    [InlineData(GameType.Killer)]
    [InlineData(GameType.KillerCompetitive)]
    public async Task Une_partie_les_affiche_tous_les_deux(GameType game)
    {
        var app = Start();
        var first = await Repository.InsertPlayerAsync("Zoé", "#FFFF0000");
        var second = await Repository.InsertPlayerAsync("Zoé", "#FF00FF00");
        var match = await Repository.CreateMatchAsync(game, 501, false, [first, second],
            game.IsTeamMode() ? new Dictionary<long, int> { [first] = 1, [second] = 2 } : null);

        await app.InvokeAsync(() => Navigator.GoToAsync(
            Routes.Scoreboard, new Dictionary<string, object> { [Routes.Parameters.MatchId] = match }));

        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll(".key")));
        AssertAlive(app);

        // Le bouton retour d'Android ouvre la question, puis la referme : jamais de sortie d'un coup.
        Assert.True(await app.InvokeAsync(Navigator.RequestBack));
        app.WaitForAssertion(() => Assert.Contains("Quitter la partie", app.Find(".modal").TextContent));
        Assert.True(await app.InvokeAsync(Navigator.RequestBack));
        app.WaitForAssertion(() => Assert.Empty(app.FindAll(".modal")));
        Assert.Equal(Routes.Scoreboard, Navigator.Current.Route);
    }

    [Fact]
    public async Task Le_tirage_du_Killer_refuse_un_chiffre_deja_pris()
    {
        var app = Start();
        var first = await Repository.InsertPlayerAsync("Alexis", "#FFFF0000");
        var second = await Repository.InsertPlayerAsync("Mère", "#FF00FF00");
        var match = await Repository.CreateMatchAsync(GameType.Killer, 0, false, [first, second]);
        await app.InvokeAsync(() => Navigator.GoToAsync(
            Routes.Scoreboard, new Dictionary<string, object> { [Routes.Parameters.MatchId] = match }));
        app.WaitForAssertion(() => Assert.Contains("Au tour de Alexis", app.Find(".sb-draw").TextContent));
        Task Pick(string number) => app.FindAll(".sb-draw-cell").Single(cell => cell.FirstElementChild!.TextContent == number).ClickAsync(new());

        await Pick("20");
        app.WaitForAssertion(() => Assert.Contains("Au tour de Mère", app.Find(".sb-draw").TextContent));
        await Pick("20");
        Assert.Contains("Au tour de Mère", app.Find(".sb-draw").TextContent);

        await Pick("19");
        app.WaitForAssertion(() => Assert.Empty(app.FindAll(".sb-draw")));
        Assert.NotEmpty(app.FindAll(".keypad"));
    }

    [Fact]
    public async Task Taper_un_nom_deja_pris_affiche_l_avertissement_puis_l_efface()
    {
        var app = Start();
        await Repository.InsertPlayerAsync("Alexis", "#FFFF0000");
        await app.InvokeAsync(() => Navigator.GoToAsync(Routes.Players));
        app.WaitForAssertion(() => Assert.Single(app.FindAll(".players-card")));
        await app.Find(".players-add").ClickAsync(new());

        await app.Find("#player-name").InputAsync(new() { Value = "alexis" });
        Assert.Contains("porte déjà ce nom", app.Find(".modal [role=status]").TextContent);

        await app.Find("#player-name").InputAsync(new() { Value = "alexis b" });
        Assert.Empty(app.FindAll(".modal [role=status]"));
    }

    [Fact]
    public async Task Le_bouton_retour_ferme_une_fenetre_ouverte_sur_un_onglet()
    {
        var app = Start();
        await app.InvokeAsync(() => Navigator.GoToAsync(Routes.Leaderboard));
        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll("[aria-label*='QR code']")));
        await app.Find("[aria-label*='QR code']").ClickAsync(new());
        Assert.NotEmpty(app.FindAll(".modal"));

        Assert.True(await app.InvokeAsync(Navigator.RequestBack));

        app.WaitForAssertion(() => Assert.Empty(app.FindAll(".modal")));
        Assert.False(await app.InvokeAsync(Navigator.RequestBack));
    }

    private sealed class NoSound : ISoundPlayer
    {
        public bool HasClip(string name) => false;

        public Task PlayAsync(string name, double volume, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void StopAll()
        {
        }
    }

    private sealed class NoVoice : ISpeechSynthesizer
    {
        public string VoiceStatus => "";

        public event EventHandler? VoiceStatusChanged { add { } remove { } }

        public Task SpeakAsync(string text, VoiceTone tone, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Stop()
        {
        }
    }

    private sealed class NoFiles : IFileExchange
    {
        public Task<bool> ShareAsync(string fileName, Func<Stream, Task> write) => Task.FromResult(false);

        public Task<PickedFile?> PickAsync() => Task.FromResult<PickedFile?>(null);
    }
}
