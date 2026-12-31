using SambarreyDart.Presentation.Settings;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Presentation.Leaderboard;

namespace SambarreyDart.Presentation.Tests.Leaderboard;

public sealed class LeaderboardViewModelTests : IDisposable
{
    private readonly DartDatabase _database = DartDatabase.OpenInMemory();
    private readonly DartRepository _repository;
    private readonly LeaderboardViewModel _viewModel;

    public LeaderboardViewModelTests()
    {
        _repository = new DartRepository(_database);
        _viewModel = new LeaderboardViewModel(_repository, new ArchivedLeaderboard(new InMemoryKeyValueStore()));
    }

    public void Dispose()
    {
        _viewModel.Dispose();
        _database.Dispose();
    }

    [Fact]
    public async Task Le_podium_prend_les_trois_premiers_et_laisse_de_cote_qui_n_a_jamais_joue()
    {
        var ids = new List<long>();
        foreach (var name in new[] { "Léa", "Hugo", "Zoé", "Oscar", "Nina" })
        {
            ids.Add(await _repository.InsertPlayerAsync(name, "#FFE91E63"));
        }

        await PlayAsync(ids[1], ids[0], ids[2], ids[3]);
        await PlayAsync(ids[1], ids[2], ids[0], ids[3]);
        await PlayAsync(ids[2], ids[1], ids[3], ids[0]);

        await _viewModel.OnAppearingAsync();

        var state = _viewModel.State;
        Assert.Equal(["Hugo", "Zoé", "Léa"], state.Podium.Select(row => row.Name));
        Assert.Equal((4, "Oscar", "0 V · 3 parties", "1 pt"),
            (state.Others[0].Position, state.Others[0].Name, state.Others[0].Summary, state.Others[0].Points));
        Assert.Equal(("2 victoires", "3 parties", "8 pts"), (state.Podium[0].Wins, state.Podium[0].Games, state.Podium[0].Points));
        Assert.Equal(["3", "2", "0", "0", "0", "67%"], state.Podium[0].ModeValues);
        Assert.Equal("Jamais joué : Nina", state.NeverPlayed);
    }

    [Fact]
    public async Task La_requete_n_est_refaite_qu_ecran_visible_et_parties_changees()
    {
        var lea = await _repository.InsertPlayerAsync("Léa", "#FFE91E63");
        var hugo = await _repository.InsertPlayerAsync("Hugo", "#FF00B0FF");
        await PlayAsync(lea, hugo);
        await _viewModel.OnAppearingAsync();
        var first = _viewModel.State;

        // Rien n'a changé : la même instance ressert.
        await _viewModel.OnDisappearingAsync();
        await _viewModel.OnAppearingAsync();
        Assert.Same(first, _viewModel.State);

        // Une séance d'entraînement ne touche pas aux statistiques.
        await _repository.StartTrainingSessionAsync(lea, default);
        await _viewModel.OnAppearingAsync();
        Assert.Same(first, _viewModel.State);

        // Caché, l'écran attend ; de retour, il se met à jour.
        await _viewModel.OnDisappearingAsync();
        await PlayAsync(hugo, lea);
        Assert.Same(first, _viewModel.State);
        await _viewModel.OnAppearingAsync();
        Assert.Equal("2 parties", _viewModel.State.Podium[0].Games);
    }

    [Fact]
    public async Task La_fiche_s_ouvre_sur_le_volet_de_l_onglet_courant()
    {
        var lea = await _repository.InsertPlayerAsync("Léa", "#FFE91E63");
        var hugo = await _repository.InsertPlayerAsync("Hugo", "#FF00B0FF");
        await PlayAsync(lea, hugo);
        await _viewModel.OnAppearingAsync();

        _viewModel.OpenSheet(lea);
        Assert.Equal(("Léa", PlayerSheetTab.Podium), (_viewModel.Sheet!.Name, _viewModel.SheetTab));

        _viewModel.SelectTab(LeaderboardTab.ByMode);
        Assert.Null(_viewModel.Sheet);
        _viewModel.OpenSheet(lea);
        Assert.Equal(PlayerSheetTab.ByMode, _viewModel.SheetTab);

        // Une seule fléchette au triple 20 : premier du palmarès, barre pleine.
        var numbers = _viewModel.Sheet!.CardsOf(PlayerSheetTab.Numbers);
        Assert.Equal(new NumberBar("20", 1, 100), Assert.Single(numbers[0].Bars));
        Assert.Equal("100,0%", numbers[0].Lines[1].Value);
        Assert.Equal("Aucune", numbers[2].Lines.Single(line => line.Label == "Cible fétiche au Cricket").Value);
    }

    [Fact]
    public async Task Une_fiche_sans_flechette_le_dit()
    {
        var hugo = await _repository.InsertPlayerAsync("Hugo", "#FF00B0FF");
        await _viewModel.OnAppearingAsync();

        _viewModel.OpenSheet(hugo);

        var favorites = _viewModel.Sheet!.CardsOf(PlayerSheetTab.Numbers)[0];
        Assert.Equal("Aucune fléchette enregistrée.", favorites.EmptyText);
        Assert.Empty(favorites.Bars);
    }

    /// <summary>Une partie de 501 terminée, joueurs donnés dans l'ordre d'arrivée ; le vainqueur lance un triple 20.</summary>
    private async Task PlayAsync(params long[] ranking)
    {
        var match = await _repository.CreateMatchAsync(GameType.X01_501, 501, false, ranking);
        await _repository.RegisterThrowAsync(match, ranking[0], 1, 1, 20, 3, false);
        await _repository.CompleteMatchAsync(
            match, ranking[0], 0, ranking.Select((id, index) => (id, index)).ToDictionary(entry => entry.id, entry => entry.index + 1));
    }
}

/// <summary>À part : ces tests dépendent de l'archive, dont l'implémentation définitive vient d'ailleurs.</summary>
public sealed class ArchivedLeaderboardTabTests : IDisposable
{
    private readonly DartDatabase _database = DartDatabase.OpenInMemory();
    private readonly ArchivedLeaderboard _archive = new(new InMemoryKeyValueStore());
    private readonly LeaderboardViewModel _viewModel;

    public ArchivedLeaderboardTabTests() => _viewModel = new LeaderboardViewModel(new DartRepository(_database), _archive);

    public void Dispose()
    {
        _viewModel.Dispose();
        _database.Dispose();
    }

    [Fact]
    public async Task L_archive_a_son_onglet_et_ne_touche_pas_au_classement_local()
    {
        Assert.False(_viewModel.HasArchive);

        _archive.Store(new RemoteLeaderboard(
            new DateTimeOffset(2026, 9, 5, 12, 0, 0, TimeSpan.Zero),
            [Player("Zoé", 4, 9, 14, null), Player("Oscar", 4, 9, 15, 42.25), Player("Inès", 7, 12, 25, 50d)]));
        _viewModel.SelectTab(LeaderboardTab.Archive);
        await _viewModel.OnAppearingAsync();

        Assert.Equal(LeaderboardTab.Archive, _viewModel.Tab);
        Assert.Equal("5 septembre 2026", _viewModel.ArchivedDate);
        Assert.Equal(["Inès", "Oscar", "Zoé"], _viewModel.ArchivedRows.Select(row => row.Name));
        Assert.Equal(["9", "4", "1", "1", "15", "42,3"], _viewModel.ArchivedRows[1].Values);
        Assert.Equal("–", _viewModel.ArchivedRows[2].Values[5]);
        Assert.Empty(_viewModel.State.Ranked);

        _archive.MarkSuperseded();
        Assert.False(_viewModel.HasArchive);
        Assert.Equal(LeaderboardTab.Podium, _viewModel.Tab);
    }

    [Fact]
    public async Task Sans_partie_terminee_l_ancien_classement_s_affiche_d_office()
    {
        _archive.Store(new RemoteLeaderboard(null, [Player("Zoé", 4, 9, 14, null)]));
        await _viewModel.OnAppearingAsync();
        Assert.Equal(LeaderboardTab.Archive, _viewModel.Tab);

        _viewModel.SelectTab(LeaderboardTab.Podium);
        Assert.Equal(LeaderboardTab.Podium, _viewModel.Tab);
    }

    [Fact]
    public async Task L_ancien_classement_manquant_est_recupere_des_que_possible()
    {
        var online = new Setup.FakeLeaderboard(
            new FetchResult(FetchStatus.Offline),
            new FetchResult(FetchStatus.Found, new RemoteLeaderboard(null, [Player("Zoé", 4, 9, 14, null)])));
        using var viewModel = new LeaderboardViewModel(new DartRepository(_database), _archive, () => online);

        await viewModel.OnAppearingAsync();
        Assert.Equal(ArchiveSearch.Unreachable, viewModel.ArchiveSearch);

        await viewModel.RecoverArchiveAsync();
        Assert.Equal(ArchiveSearch.Idle, viewModel.ArchiveSearch);
        Assert.Equal(LeaderboardTab.Archive, viewModel.Tab);

        await viewModel.RecoverArchiveAsync();
        Assert.Equal(2, online.Fetches);
    }

    [Fact]
    public async Task Le_classement_publie_par_cet_appareil_n_est_pas_un_ancien_classement()
    {
        _archive.MarkPublishedHere(null);
        var online = new Setup.FakeLeaderboard(new FetchResult(FetchStatus.Found, new RemoteLeaderboard(null, [Player("Zoé", 4, 9, 14, null)])));
        using var viewModel = new LeaderboardViewModel(new DartRepository(_database), _archive, () => online);

        await viewModel.OnAppearingAsync();

        Assert.Equal(0, online.Fetches);
        Assert.False(viewModel.HasArchive);
    }

    private static Dictionary<string, object?> Player(string name, long wins, long games, long points, double? ppr) => new()
    {
        ["name"] = name, ["avatarColorHex"] = "#E91E63", ["totalWins"] = wins, ["gamesPlayed"] = games,
        ["secondPlaces"] = 1L, ["thirdPlaces"] = 1L, ["podiumPoints"] = points, ["x01PPR"] = ppr,
    };
}
