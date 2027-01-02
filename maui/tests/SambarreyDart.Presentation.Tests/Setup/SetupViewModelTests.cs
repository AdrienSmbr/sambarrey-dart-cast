using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Presentation.Leaderboard;
using SambarreyDart.Presentation.Services;
using SambarreyDart.Presentation.Settings;
using SambarreyDart.Presentation.Setup;

namespace SambarreyDart.Presentation.Tests.Setup;

public sealed class SetupViewModelTests : IDisposable
{
    private readonly DartDatabase _database = DartDatabase.OpenInMemory();
    private readonly DartRepository _repository;
    private readonly InMemoryKeyValueStore _store = new();
    private readonly FakeNavigation _navigation = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeCast _cast = new();

    public SetupViewModelTests() => _repository = new DartRepository(_database);

    public void Dispose() => _database.Dispose();

    private static FetchResult Found(params string[] names) => new(FetchStatus.Found, new RemoteLeaderboard(null,
        names.Select(name => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
        {
            ["name"] = name, ["avatarColorHex"] = "#E91E63", ["gamesPlayed"] = 3L,
        }).ToList()));

    private SetupViewModel Create(ILeaderboardPublisher? leaderboard = null, double width = 768) => new(
        () => _repository, _navigation, _dialogs, _cast, new FakeDevice(width),
        new FirstLaunch(() => leaderboard ?? new FakeLeaderboard(new FetchResult(FetchStatus.NotFound)),
            new ArchivedLeaderboard(_store), _store));

    private async Task<List<long>> AddPlayersAsync(int count)
    {
        var ids = new List<long>();
        for (var i = 0; i < count; i++) ids.Add(await _repository.InsertPlayerAsync($"Joueur {i}", "#FFE53935"));
        return ids;
    }

    [Fact]
    public async Task Lancer_une_partie_en_duo_enregistre_les_equipes_et_ouvre_la_partie()
    {
        var ids = await AddPlayersAsync(4);
        var model = Create();
        await model.OnAppearingAsync();
        model.OpenConfiguration();
        Assert.Equal(SetupDialog.None, model.Dialog);

        model.Update(setup =>
        {
            foreach (var id in ids) setup.Toggle(id);
            setup.SelectFamily(GameFamily.Cricket);
            setup.SetDuo(true);
            setup.MoveTeam(0, 1);
        });
        model.OpenConfiguration();
        model.OpenOrder();
        Assert.Equal(SetupDialog.Teams, model.Dialog);
        model.CloseDialog();
        Assert.Equal(SetupDialog.Configuration, model.Dialog);
        await model.StartAsync();

        var (route, parameters) = Assert.Single(_navigation.Visits);
        Assert.Equal(Routes.Scoreboard, route);
        var matchId = (long)parameters![Routes.Parameters.MatchId];
        Assert.Equal(GameType.CricketTeam, (await _repository.GetMatchByIdAsync(matchId))!.GameType);
        var lineup = await _repository.GetMatchPlayersAsync(matchId);
        Assert.Equal([ids[1], ids[0], ids[3], ids[2]], lineup.Select(player => player.PlayerId));
        Assert.Equal([2, 1, 2, 1], lineup.Select(player => player.TeamNumber));
        Assert.False(model.HasSelection);
    }

    [Fact]
    public async Task Les_parties_en_cours_se_reprennent_et_se_suppriment()
    {
        var ids = await AddPlayersAsync(2);
        var matchId = await _repository.CreateMatchAsync(GameType.X01_501, 701, false, ids);
        await _repository.RegisterThrowAsync(matchId, ids[0], 3, 1, 20, 1, false);
        var model = Create();
        await model.OnAppearingAsync();

        var match = Assert.Single(model.Matches);
        Assert.Equal(new ResumableMatch(matchId, "701", $"Tour 3 · {string.Join(", ", ids.Select(id => model.Players.Single(player => player.Id == id).Name))}"), match);
        await model.ResumeAsync(match);
        Assert.Equal(matchId, _navigation.Visits[0].Parameters![Routes.Parameters.MatchId]);

        _dialogs.Answer = false;
        await model.DeleteAsync(match);
        Assert.NotNull(await _repository.GetMatchByIdAsync(matchId));
        _dialogs.Answer = true;
        await model.DeleteAsync(match);
        await Eventually.True(() => model.Matches.Count == 0);
    }

    [Fact]
    public async Task La_liste_des_parties_en_cours_reste_ouverte_jusqu_a_la_derniere()
    {
        var ids = await AddPlayersAsync(2);
        await _repository.CreateMatchAsync(GameType.Cricket, 301, false, ids);
        await _repository.CreateMatchAsync(GameType.X01_501, 501, false, ids);
        var model = Create();
        model.OpenResume();
        Assert.Equal(SetupDialog.None, model.Dialog);
        await model.OnAppearingAsync();
        model.OpenResume();

        _dialogs.Answer = true;
        await model.DeleteAsync(model.Matches[0]);
        await Eventually.True(() => model.Matches.Count == 1);
        Assert.Equal(SetupDialog.Resume, model.Dialog);
        await model.DeleteAsync(model.Matches[0]);
        await Eventually.True(() => model.Matches.Count == 0);
        Assert.Equal(SetupDialog.None, model.Dialog);
    }

    [Fact]
    public async Task Deux_homonymes_de_l_ancien_classement_donnent_deux_joueurs()
    {
        var remote = new RemoteLeaderboard(null,
        [
            new Dictionary<string, object?> { ["name"] = "Zoé", ["avatarColorHex"] = "#E91E63" },
            new Dictionary<string, object?> { ["name"] = "Zoé", ["avatarColorHex"] = "#00ACC1" },
        ]);
        var model = Create(new FakeLeaderboard(new FetchResult(FetchStatus.Found, remote)));
        await model.OnAppearingAsync();
        await Eventually.True(() => model.FirstLaunch.Step == FirstLaunchStep.Found);

        await model.CreateFoundPlayersAsync();

        Assert.Equal(["#FF00ACC1", "#FFE91E63"], model.Players.Select(player => player.AvatarColorHex).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Un_telephone_sans_tele_ne_lance_ni_ne_reprend_rien()
    {
        var ids = await AddPlayersAsync(2);
        await _repository.CreateMatchAsync(GameType.Cricket, 301, false, ids);
        var model = Create(width: 390);
        await model.OnAppearingAsync();
        model.GoToStep(SetupStep.Game);
        Assert.Equal(SetupStep.Players, model.Step);

        model.Update(setup => setup.Toggle(ids[0]));
        model.GoToStep(SetupStep.Rules);
        Assert.Equal(SetupStep.Rules, model.Step);
        await model.StartAsync();
        await model.ResumeAsync(model.Matches[0]);
        Assert.Empty(_navigation.Visits);

        _cast.IsConnected = true;
        await model.StartAsync();
        Assert.Single(_navigation.Visits);
    }

    [Fact]
    public async Task Le_premier_lancement_cree_les_anciens_joueurs_sans_doublon()
    {
        var model = Create(new FakeLeaderboard(Found("Éloïse", "eloise ", "Hugo", " ")));
        await model.OnAppearingAsync();
        await Eventually.True(() => model.FirstLaunch.Step == FirstLaunchStep.Found);
        Assert.Equal(["Éloïse", "Hugo"], model.FirstLaunch.Players.Select(player => player.Name));

        await model.CreateFoundPlayersAsync();
        Assert.Equal(FirstLaunchStep.Hidden, model.FirstLaunch.Step);
        Assert.Equal(["Hugo", "Éloïse"], model.Players.Select(player => player.Name).Order(StringComparer.Ordinal));
        Assert.All(model.Players, player => Assert.Equal("#FFE91E63", player.AvatarColorHex));
        Assert.True(new ArchivedLeaderboard(_store).IsVisible);
    }

    [Fact]
    public async Task Hors_ligne_on_peut_reessayer_ou_commencer_sans()
    {
        var leaderboard = new FakeLeaderboard(new FetchResult(FetchStatus.Offline), Found("Hugo"));
        var model = Create(leaderboard);
        await model.OnAppearingAsync();
        await Eventually.True(() => model.FirstLaunch.Step == FirstLaunchStep.Offline);
        await model.FirstLaunch.SearchAsync();
        Assert.Equal(FirstLaunchStep.Found, model.FirstLaunch.Step);
        model.FirstLaunch.Decline();

        var relaunched = Create(leaderboard);
        await relaunched.OnAppearingAsync();
        Assert.Equal(FirstLaunchStep.Hidden, relaunched.FirstLaunch.Step);
        Assert.Equal(2, leaderboard.Fetches);
    }

    [Fact]
    public async Task Avec_des_joueurs_le_classement_en_ligne_n_est_pas_consulte()
    {
        await AddPlayersAsync(1);
        var leaderboard = new FakeLeaderboard(Found("Hugo"));
        var model = Create(leaderboard);
        await model.OnAppearingAsync();
        Assert.Equal(FirstLaunchStep.Hidden, model.FirstLaunch.Step);
        Assert.Equal(0, leaderboard.Fetches);
    }
}
