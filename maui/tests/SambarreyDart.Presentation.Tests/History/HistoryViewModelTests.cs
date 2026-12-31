using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Presentation.History;
using SambarreyDart.Presentation.Services;

namespace SambarreyDart.Presentation.Tests.History;

public sealed class HistoryViewModelTests : IDisposable
{
    private readonly DartDatabase _database = DartDatabase.OpenInMemory();
    private readonly DartRepository _repository;
    private readonly FakeNavigation _navigation = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly HistoryViewModel _viewModel;

    public HistoryViewModelTests()
    {
        _repository = new DartRepository(_database);
        _viewModel = new HistoryViewModel(_repository, _navigation, _dialogs);
    }

    public void Dispose()
    {
        _viewModel.Dispose();
        _database.Dispose();
    }

    [Fact]
    public async Task La_liste_se_charge_par_pages_et_se_replie_en_quittant_l_ecran()
    {
        var (lea, hugo) = await AddTwoPlayersAsync();
        for (var i = 0; i < 70; i++) await CreateAsync(GameType.Cricket, lea, hugo);

        await _viewModel.OnAppearingAsync();
        Assert.Equal((70, HistoryViewModel.PageSize, 40), (_viewModel.State.Total, _viewModel.State.Rows.Count, _viewModel.State.Remaining));

        _viewModel.ShowMore();
        _viewModel.ShowMore();
        Assert.Equal((70, 0), (_viewModel.State.Rows.Count, _viewModel.State.Remaining));

        await _viewModel.OnDisappearingAsync();
        Assert.Equal(HistoryViewModel.PageSize, _viewModel.State.Rows.Count);
    }

    [Fact]
    public async Task Le_filtre_d_etat_separe_les_parties_a_reprendre()
    {
        var (lea, hugo) = await AddTwoPlayersAsync();
        var running = await CreateAsync(GameType.X01_501, lea, hugo);
        var done = await CreateAsync(GameType.Killer, lea, hugo);
        await WinAsync(done, lea, hugo);
        await _viewModel.OnAppearingAsync();

        _viewModel.SetFilter(HistoryFilter.InProgress);
        var row = Assert.Single(_viewModel.State.Rows);
        Assert.Equal((running, false, null), (row.Id, row.IsCompleted, row.WinnerNames));

        _viewModel.SetFilter(HistoryFilter.Completed);
        row = Assert.Single(_viewModel.State.Rows);
        Assert.Equal((done, true, "Léa"), (row.Id, row.IsCompleted, row.WinnerNames));
    }

    [Fact]
    public async Task Le_face_a_face_ne_garde_que_les_parties_communes_et_compte_par_famille_de_jeu()
    {
        var (lea, hugo) = await AddTwoPlayersAsync();
        var zoe = await _repository.InsertPlayerAsync("Zoé", "#FF43A047");
        await WinAsync(await CreateAsync(GameType.X01_301, lea, hugo), lea, hugo);
        await WinAsync(await CreateAsync(GameType.CricketTeam, lea, hugo), hugo, lea);
        await WinAsync(await CreateAsync(GameType.KillerCompetitive, lea, hugo, zoe), lea, hugo);
        await WinAsync(await CreateAsync(GameType.X01_501, lea, zoe), lea, zoe);
        await CreateAsync(GameType.X01_501, lea, hugo);
        await _viewModel.OnAppearingAsync();

        _viewModel.SetFirst(lea);
        Assert.Equal((5, null), (_viewModel.State.Total, _viewModel.State.HeadToHead));

        _viewModel.SetSecond(hugo);
        var bilan = _viewModel.State.HeadToHead!;
        Assert.Equal((4, 4), (_viewModel.State.Total, bilan.TotalMatches));
        Assert.Equal((2, 1, 0, 1), (bilan.First.Wins, bilan.First.X01Wins, bilan.First.CricketWins, bilan.First.KillerWins));
        Assert.Equal((1, 0, 1, 0), (bilan.Second.Wins, bilan.Second.X01Wins, bilan.Second.CricketWins, bilan.Second.KillerWins));

        // Le bilan reste entier même si la liste ne montre que les parties en cours.
        _viewModel.SetFilter(HistoryFilter.InProgress);
        Assert.Equal((1, 4), (_viewModel.State.Total, _viewModel.State.HeadToHead!.TotalMatches));

        _viewModel.SetSecond(lea);
        Assert.Null(_viewModel.State.HeadToHead);
    }

    [Fact]
    public async Task Supprimer_demande_confirmation_puis_retire_la_partie_et_ses_lancers()
    {
        var (lea, hugo) = await AddTwoPlayersAsync();
        var match = await CreateAsync(GameType.X01_501, lea, hugo);
        await _repository.RegisterThrowAsync(match, lea, 1, 1, 20, 3, false);
        await _viewModel.OnAppearingAsync();
        var row = _viewModel.State.Rows[0];
        await _viewModel.OpenDetailAsync(row);

        _dialogs.Answer = false;
        await _viewModel.DeleteAsync(row);
        Assert.NotNull(await _repository.GetMatchByIdAsync(match));
        Assert.NotNull(_viewModel.Selected);

        _dialogs.Answer = true;
        await _viewModel.DeleteAsync(row);
        Assert.Null(await _repository.GetMatchByIdAsync(match));
        Assert.Empty(await _repository.GetMatchThrowsAsync(match));
        Assert.Null(_viewModel.Selected);
        await _viewModel.OnAppearingAsync();
        Assert.Empty(_viewModel.State.Rows);
    }

    [Fact]
    public async Task Reprendre_ouvre_le_tableau_des_scores_de_la_partie()
    {
        var (lea, hugo) = await AddTwoPlayersAsync();
        var match = await CreateAsync(GameType.Cricket, lea, hugo);
        await _viewModel.OnAppearingAsync();

        await _viewModel.ResumeAsync(_viewModel.State.Rows[0]);

        Assert.Equal(Routes.Scoreboard, _navigation.Route);
        Assert.Equal(match, _navigation.Parameters![Routes.Parameters.MatchId]);
    }

    [Fact]
    public async Task Rien_n_est_relu_tant_que_l_ecran_est_cache()
    {
        var (lea, hugo) = await AddTwoPlayersAsync();
        await CreateAsync(GameType.Cricket, lea, hugo);
        await _viewModel.OnAppearingAsync();
        await _viewModel.OnDisappearingAsync();

        await CreateAsync(GameType.Killer, lea, hugo);
        Assert.Equal(1, _viewModel.State.Total);

        await _viewModel.OnAppearingAsync();
        Assert.Equal(2, _viewModel.State.Total);
    }

    private async Task<(long Lea, long Hugo)> AddTwoPlayersAsync() =>
        (await _repository.InsertPlayerAsync("Léa", "#FFE91E63"), await _repository.InsertPlayerAsync("Hugo", "#FF00B0FF"));

    private Task<long> CreateAsync(GameType type, params long[] players) =>
        _repository.CreateMatchAsync(type, 501, false, players);

    private Task WinAsync(long match, long winner, long loser) =>
        _repository.CompleteMatchAsync(match, winner, 0, new Dictionary<long, int> { [winner] = 1, [loser] = 2 });

    private sealed class FakeNavigation : INavigationService
    {
        public string? Route { get; private set; }
        public IReadOnlyDictionary<string, object>? Parameters { get; private set; }

        public Task GoToAsync(string route, IReadOnlyDictionary<string, object>? parameters = null)
        {
            (Route, Parameters) = (route, parameters);
            return Task.CompletedTask;
        }

        public Task GoBackAsync() => Task.CompletedTask;
    }

    private sealed class FakeDialogs : IDialogService
    {
        public bool Answer { get; set; }

        public Task AlertAsync(string title, string message, string accept = "OK") => Task.CompletedTask;

        public Task<bool> ConfirmAsync(
            string title, string message, string accept = "Confirmer", string cancel = "Annuler", bool isDestructive = false) =>
            Task.FromResult(Answer);

        public Task<string?> PromptAsync(
            string title, string? message = null, string? initialValue = null, string? placeholder = null,
            string accept = "Valider", string cancel = "Annuler") => Task.FromResult<string?>(null);

        public Task<int?> ChooseAsync(string title, IReadOnlyList<string> options, string cancel = "Annuler") =>
            Task.FromResult<int?>(null);

        public void Toast(string message)
        {
        }
    }
}
