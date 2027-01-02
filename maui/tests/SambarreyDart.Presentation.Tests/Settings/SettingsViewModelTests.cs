using System.Text;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Data;
using SambarreyDart.Data.Transfer;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Presentation.Settings;
using SambarreyDart.Presentation.Tests.Support;

namespace SambarreyDart.Presentation.Tests.Settings;

public sealed class SettingsViewModelTests : IDisposable
{
    private readonly DartDatabase _database = DartDatabase.OpenInMemory();
    private readonly DartRepository _repository;
    private readonly ScriptedDialogs _dialogs = new();
    private readonly FakePublisher _publisher = new();
    private readonly SettingsViewModel _viewModel;
    private readonly string _folder = Directory.CreateTempSubdirectory("reglages").FullName;
    private int _imported;

    public SettingsViewModelTests()
    {
        _repository = new DartRepository(_database);
        _viewModel = new SettingsViewModel(_repository, new DatabaseTransfer(_repository), _publisher, _dialogs);
        _viewModel.MatchesImported += () => _imported++;
    }

    public void Dispose()
    {
        _database.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Fusionner_ajoute_les_parties_puis_ne_les_double_pas()
    {
        var file = await BackupWithAsync("Camille", "Jules");

        await _viewModel.PrepareImportAsync("sauvegarde.sql", file);
        await _viewModel.MergeAsync();

        Assert.Equal(1, _imported);
        Assert.StartsWith("Fusion terminée. Ajouts : 1\u00A0partie, 1\u00A0lancer, 2\u00A0joueurs", _viewModel.State.Notice!.Text);

        await _viewModel.PrepareImportAsync("sauvegarde.sql", file);
        await _viewModel.MergeAsync();

        Assert.Equal(1, _imported);
        Assert.Contains("rien n'a été ajouté", _viewModel.State.Notice!.Text);
        Assert.Single(await _repository.GetAllMatchesAsync());
    }

    [Fact]
    public async Task Remplacer_efface_puis_restaure_et_previent()
    {
        await _repository.InsertPlayerAsync("Inès", "#FF00B0FF");
        await _viewModel.PrepareImportAsync("sauvegarde.sql", await BackupWithAsync("Camille", "Jules"));

        await _viewModel.ReplaceAsync();

        Assert.Equal(["Camille", "Jules"], (await _repository.GetAllPlayersAsync()).Select(player => player.Name).Order());
        Assert.Equal("Sauvegarde restaurée : 2\u00A0joueurs, 1\u00A0partie, 1\u00A0lancer.", _viewModel.State.Notice!.Text);
        Assert.Equal(1, _imported);
    }

    [Fact]
    public async Task Remplacer_par_un_fichier_etranger_ne_vide_pas_la_base()
    {
        await _repository.InsertPlayerAsync("Inès", "#FF00B0FF");
        var file = Path.Combine(_folder, "photo.txt");
        await File.WriteAllTextAsync(file, "rien à voir ;\nDROP TABLE players;");
        await _viewModel.PrepareImportAsync("photo.txt", file);

        await _viewModel.ReplaceAsync();

        Assert.True(_viewModel.State.Notice!.IsError);
        Assert.Single(await _repository.GetAllPlayersAsync());
        Assert.Equal(0, _imported);
    }

    [Fact]
    public async Task Une_base_brute_ne_peut_que_se_fusionner()
    {
        await _repository.InsertPlayerAsync("Inès", "#FF00B0FF");
        var file = Path.Combine(_folder, "sambarrey_dart_db");
        await File.WriteAllBytesAsync(file, Encoding.ASCII.GetBytes("SQLite format 3\0reste"));

        await _viewModel.PrepareImportAsync("sambarrey_dart_db", file);
        Assert.False(_viewModel.State.Pending!.CanReplace);

        await _viewModel.ReplaceAsync();
        Assert.Single(await _repository.GetAllPlayersAsync());
    }

    [Fact]
    public async Task Refuser_la_confirmation_ne_supprime_rien()
    {
        await PlayAsync(_repository, "Camille", "Jules");
        _dialogs.Confirms = false;

        await _viewModel.PurgeAsync();
        await _viewModel.DeleteOrphanPlayersAsync();

        Assert.Single(await _repository.GetAllMatchesAsync());
        Assert.Contains("Seront supprimés : 1\u00A0partie, 1\u00A0lancer.", _dialogs.Asked[0]);
    }

    [Fact]
    public async Task Tout_effacer_ignore_les_filtres_et_demande_deux_fois()
    {
        await PlayAsync(_repository, "Camille", "Jules");
        await _viewModel.ToggleGameTypeAsync(GameType.Cricket);
        Assert.Equal(0, _viewModel.State.Preview!.Matches);
        Assert.False(_viewModel.State.CanPurge);

        await _viewModel.SetScopeAsync(PurgeScope.Everything);
        Assert.Equal(new PurgePreview(1, 1, 2), _viewModel.State.Preview);
        await _viewModel.PurgeAsync();

        // Le résultat s'affiche dans la rubrique du ménage, pas dans celle de la sauvegarde.
        Assert.NotNull(_viewModel.State.Notice);
        Assert.Equal(SettingsArea.Cleanup, _viewModel.State.NoticeArea);
        Assert.Equal(2, _dialogs.Asked.Count);
        Assert.Empty(await _repository.GetAllMatchesAsync());
        Assert.Empty(await _repository.GetAllPlayersAsync());
        Assert.Equal("Supprimés : 1\u00A0partie et 2\u00A0joueurs.", _viewModel.State.Notice!.Text);
    }

    [Fact]
    public async Task Un_export_rate_est_signale_et_libere_l_ecran()
    {
        await _viewModel.ExportAsync((_, write) => throw new IOException("Disque plein."));

        Assert.False(_viewModel.State.IsBusy);
        Assert.Equal(new SettingsNotice("Disque plein.", IsError: true), _viewModel.State.Notice);
    }

    [Fact]
    public async Task Un_fichier_introuvable_est_signale_dans_la_sauvegarde()
    {
        await _viewModel.DeleteOrphanPlayersAsync();

        await _viewModel.PrepareImportAsync("absent.sql", Path.Combine(_folder, "absent.sql"));

        Assert.True(_viewModel.State.Notice!.IsError);
        Assert.Equal(SettingsArea.Backup, _viewModel.State.NoticeArea);
        Assert.Null(_viewModel.State.Pending);
    }

    [Fact]
    public async Task Rien_n_est_publie_sans_partie()
    {
        await _viewModel.PublishAsync();

        Assert.Equal(0, _publisher.Calls);
        Assert.True(_viewModel.State.PublishNotice!.IsError);
    }

    [Fact]
    public async Task Le_refus_d_un_classement_plus_riche_est_explique()
    {
        await PlayAsync(_repository, "Camille", "Jules");
        _publisher.Result = PublishResult.SkippedRemoteIsRicher(2, 1234);

        await _viewModel.PublishAsync();

        Assert.Equal(1, _publisher.Calls);
        Assert.False(_publisher.Forced);
        Assert.Contains("1\u202F234 contre 2", _viewModel.State.PublishNotice!.Text);
        Assert.False(_viewModel.State.IsPublishing);
    }

    private async Task<string> BackupWithAsync(params string[] names)
    {
        using var database = DartDatabase.OpenInMemory();
        var repository = new DartRepository(database);
        await PlayAsync(repository, names);
        var path = Path.Combine(_folder, "sauvegarde.sql");
        await using var file = File.Create(path);
        Assert.IsType<TransferResult.Success>(await new DatabaseTransfer(repository).ExportAsync(file));
        return path;
    }

    private static async Task PlayAsync(DartRepository repository, params string[] names)
    {
        var ids = new List<long>();
        foreach (var name in names) ids.Add(await repository.InsertPlayerAsync(name, "#FFE91E63"));
        var match = await repository.CreateMatchAsync(GameType.X01_501, 501, false, ids, new Dictionary<long, int>());
        await repository.RegisterThrowAsync(match, ids[0], 1, 1, 20, 3, false);
        await repository.CompleteMatchAsync(match, ids[0], 0, ids.Select((id, index) => (id, index)).ToDictionary(e => e.id, e => e.index + 1), null);
    }

    private sealed class FakePublisher : ILeaderboardPublisher
    {
        public int Calls { get; private set; }

        public bool Forced { get; private set; }

        public PublishResult Result { get; set; } = PublishResult.Published(1, null, null);

        public Task<PublishResult> PublishAsync(
            IReadOnlyList<IReadOnlyDictionary<string, object?>> players, bool force = false, CancellationToken ct = default)
        {
            Calls++;
            Forced = force;
            return Task.FromResult(Result);
        }

        public Task<RemoteLeaderboard?> FetchAsync(CancellationToken ct = default) => Task.FromResult<RemoteLeaderboard?>(null);

        public Task<FetchResult> TryFetchAsync(CancellationToken ct = default) => throw new NotSupportedException();
    }
}
