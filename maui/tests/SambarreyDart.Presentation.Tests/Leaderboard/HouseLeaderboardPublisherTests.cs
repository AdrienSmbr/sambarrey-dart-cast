using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Presentation.Leaderboard;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Presentation.Tests.Leaderboard;

public sealed class HouseLeaderboardPublisherTests
{
    private readonly InMemoryKeyValueStore _store = new();
    private readonly Online _online = new();
    private readonly ArchivedLeaderboard _archive;
    private readonly HouseLeaderboardPublisher _publisher;

    public HouseLeaderboardPublisherTests()
    {
        _archive = new ArchivedLeaderboard(_store);
        _publisher = new HouseLeaderboardPublisher(_online, _archive);
    }

    private static IReadOnlyList<IReadOnlyDictionary<string, object?>> Games(long count) =>
        [new Dictionary<string, object?> { ["name"] = "Zoé", ["gamesPlayed"] = count }];

    [Theory]
    [InlineData(1)]
    [InlineData(40)]
    [InlineData(500)]
    public async Task Une_base_neuve_ne_remplace_jamais_le_classement_de_la_maison(long localGames)
    {
        _online.Remote = new FetchResult(FetchStatus.Found, new RemoteLeaderboard(null, Games(40)));

        var result = await _publisher.PublishAsync(Games(localGames));

        Assert.Equal(PublishStatus.SkippedRemoteIsRicher, result.Status);
        Assert.Equal(0, _online.Writes);
    }

    [Fact]
    public async Task L_import_des_vraies_parties_ouvre_la_publication()
    {
        _online.Remote = new FetchResult(FetchStatus.Found, new RemoteLeaderboard(null, Games(40)));
        _archive.MarkSuperseded();

        Assert.True((await _publisher.PublishAsync(Games(41))).IsPublished);
    }

    /// <summary>L'import a eu lieu avant que l'ancien classement ait pu être lu : rien ne disait encore s'il le couvrait.</summary>
    [Theory]
    [InlineData(39, PublishStatus.SkippedRemoteIsRicher)]
    [InlineData(40, PublishStatus.Published)]
    public async Task Un_import_hors_ligne_n_ouvre_la_publication_que_s_il_couvre_l_ancien_classement(long imported, PublishStatus expected)
    {
        _archive.OnMatchesImported(imported);
        Assert.False(_archive.IsSuperseded);
        _online.Remote = new FetchResult(FetchStatus.Found, new RemoteLeaderboard(null, Games(40)));

        var result = await _publisher.PublishAsync(Games(500));

        Assert.Equal(expected, result.Status);
        Assert.Equal(expected == PublishStatus.Published ? 1 : 0, _online.Writes);
    }

    [Fact]
    public async Task L_appareil_a_l_origine_du_classement_continue_de_le_publier()
    {
        _online.Remote = new FetchResult(FetchStatus.NotFound);
        Assert.True((await _publisher.PublishAsync(Games(1))).IsPublished);

        _online.Remote = new FetchResult(FetchStatus.Found, new RemoteLeaderboard(null, Games(1)));
        Assert.True((await _publisher.PublishAsync(Games(2))).IsPublished);
    }

    [Theory]
    [InlineData(FetchStatus.Offline, PublishStatus.Offline)]
    [InlineData(FetchStatus.Failed, PublishStatus.Failed)]
    public async Task Sans_reponse_du_serveur_rien_n_est_ecrit(FetchStatus fetch, PublishStatus expected)
    {
        _online.Remote = new FetchResult(fetch);

        Assert.Equal(expected, (await _publisher.PublishAsync(Games(500))).Status);
        Assert.Equal(0, _online.Writes);
    }

    [Fact]
    public async Task La_version_publiee_est_retenue_d_un_lancement_a_l_autre()
    {
        Assert.True((await _publisher.PublishAsync(Games(1))).IsPublished);

        Assert.Equal("v1", new ArchivedLeaderboard(_store).PublishedVersion);
    }

    private sealed class Online : ILeaderboardPublisher
    {
        public FetchResult Remote { get; set; } = new(FetchStatus.NotFound);
        public int Writes { get; private set; }

        public Task<PublishResult> PublishAsync(
            IReadOnlyList<IReadOnlyDictionary<string, object?>> players, bool force = false, CancellationToken ct = default)
        {
            Writes++;
            return Task.FromResult(PublishResult.Published(1, null, null) with { Version = "v1" });
        }

        public Task<RemoteLeaderboard?> FetchAsync(CancellationToken ct = default) => Task.FromResult(Remote.Leaderboard);

        public Task<FetchResult> TryFetchAsync(CancellationToken ct = default) => Task.FromResult(Remote);
    }
}
