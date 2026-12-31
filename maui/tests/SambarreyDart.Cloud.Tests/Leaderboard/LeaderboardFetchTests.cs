using System.Net;
using SambarreyDart.Cloud.Auth;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Cloud.Tests.Support;

namespace SambarreyDart.Cloud.Tests.Leaderboard;

public class LeaderboardFetchTests
{
    private static readonly FirebaseConfig Config = new("projet-test", "cle-test");

    private readonly FakeFirebase _firebase = new();

    private LeaderboardPublisher CreatePublisher(FirebaseConfig? config = null) =>
        new(_firebase.CreateClient(), new InMemoryTokenStore(), config ?? Config);

    [Fact]
    public async Task La_lecture_est_un_GET_public_sans_authentification()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.Document());

        await CreatePublisher().FetchAsync();

        var request = Assert.Single(_firebase.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(
            "https://firestore.googleapis.com/v1/projects/projet-test/databases/(default)/documents/leaderboard/current",
            request.Url);
        Assert.Null(request.Authorization);
    }

    [Fact]
    public async Task Le_document_reel_se_lit_en_date_et_en_joueurs()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.Document());

        var leaderboard = await CreatePublisher().FetchAsync();

        Assert.NotNull(leaderboard);
        Assert.Equal(LeaderboardFixture.UpdatedAt, leaderboard.UpdatedAt);
        Assert.Equal(LeaderboardFixture.UpdatedAt.ToUnixTimeMilliseconds(), leaderboard.UpdatedAtMillis);
        Assert.Equal(["Capucine", "Barnabé", "Zoé"], leaderboard.Players.Select(p => p["name"]));
        Assert.Equal(LeaderboardFixture.TotalGamesPlayed, leaderboard.TotalGamesPlayed);
    }

    [Fact]
    public async Task Chaque_joueur_porte_les_quarante_champs_du_document_reel_avec_leurs_types()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.Document());

        var leaderboard = await CreatePublisher().FetchAsync();

        foreach (var player in leaderboard!.Players)
        {
            Assert.Equal(40, player.Count);
            Assert.IsType<string>(player["name"]);
            Assert.IsType<string>(player["avatarColorHex"]);
            Assert.All(LeaderboardFixture.IntegerFields, field => Assert.IsType<long>(player[field]));
            // Y compris les ratios entiers, que Firestore renvoie sans décimale.
            Assert.All(LeaderboardFixture.DoubleFields, field => Assert.IsType<double>(player[field]));
        }

        var first = leaderboard.Players[0];
        Assert.Equal("#4CAF50", first["avatarColorHex"]);
        Assert.Equal(12L, first["gamesPlayed"]);
        Assert.Equal(58.33333206176758, first["winRatio"]);
        Assert.Equal(13.25, first["x01PPD"]);
        Assert.Equal(100.0, leaderboard.Players[2]["winRatio"]);
    }

    [Fact]
    public async Task Un_document_absent_donne_null_et_NotFound()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound, Replies.Error(404, "NOT_FOUND", "Document introuvable"));
        var publisher = CreatePublisher();

        Assert.Null(await publisher.FetchAsync());
        var result = await publisher.TryFetchAsync();
        Assert.Equal(FetchStatus.NotFound, result.Status);
        Assert.Null(result.Leaderboard);
    }

    [Fact]
    public async Task Hors_ligne_donne_null_et_Offline()
    {
        _firebase.Document.ThenThrows(new HttpRequestException("Pas de réseau"));
        var publisher = CreatePublisher();

        Assert.Null(await publisher.FetchAsync());
        var result = await publisher.TryFetchAsync();
        Assert.Equal(FetchStatus.Offline, result.Status);
        Assert.Contains("Pas de réseau", result.Message);
    }

    [Fact]
    public async Task Un_delai_depasse_donne_Offline()
    {
        _firebase.Document.ThenHangs();

        var result = await CreatePublisher(Config with { Timeout = TimeSpan.FromMilliseconds(50) }).TryFetchAsync();

        Assert.Equal(FetchStatus.Offline, result.Status);
    }

    [Theory]
    [InlineData("ceci n'est pas du JSON")]
    [InlineData("\"une chaîne\"")]
    [InlineData("")]
    public async Task Un_JSON_invalide_donne_null_et_Failed(string body)
    {
        _firebase.Document.ThenOk(body);
        var publisher = CreatePublisher();

        Assert.Null(await publisher.FetchAsync());
        Assert.Equal(FetchStatus.Failed, (await publisher.TryFetchAsync()).Status);
    }

    [Fact]
    public async Task Une_erreur_serveur_donne_Failed_avec_le_message_de_Google()
    {
        _firebase.Document.Then(HttpStatusCode.Forbidden, Replies.Error(403, "PERMISSION_DENIED", "Missing or insufficient permissions."));

        var result = await CreatePublisher().TryFetchAsync();

        Assert.Equal(FetchStatus.Failed, result.Status);
        Assert.Equal("Lecture du classement en ligne échouée (HTTP 403 : Missing or insufficient permissions.).", result.Message);
    }

    [Fact]
    public async Task Une_config_invalide_donne_Failed_sans_aucun_appel()
    {
        var result = await CreatePublisher(new FirebaseConfig("", "cle-test")).TryFetchAsync();

        Assert.Equal(FetchStatus.Failed, result.Status);
        Assert.Empty(_firebase.Requests);
    }

    [Fact]
    public async Task L_annulation_de_l_appelant_donne_Failed_sans_exception()
    {
        _firebase.Document.ThenHangs();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        var result = await CreatePublisher().TryFetchAsync(cancellation.Token);

        Assert.Equal(FetchStatus.Failed, result.Status);
        Assert.Null(await CreatePublisher().FetchAsync(new CancellationToken(canceled: true)));
    }

    [Fact]
    public void Un_classement_vide_se_lit_sans_joueurs()
    {
        var empty = LeaderboardPublisher.ParseDocument(LeaderboardFixture.Document([]));

        Assert.NotNull(empty);
        Assert.Empty(empty.Players);
        Assert.Equal(0, empty.TotalGamesPlayed);
        Assert.Equal(LeaderboardFixture.UpdatedAt, empty.UpdatedAt);
    }

    [Fact]
    public void Un_document_sans_date_ni_joueurs_se_lit_vide()
    {
        var leaderboard = LeaderboardPublisher.ParseDocument("""{"name":"x","fields":{"players":{"stringValue":"pas une liste"}}}""");

        Assert.NotNull(leaderboard);
        Assert.Null(leaderboard.UpdatedAt);
        Assert.Null(leaderboard.UpdatedAtMillis);
        Assert.Empty(leaderboard.Players);
    }

    [Fact]
    public void Les_entrees_de_players_qui_ne_sont_pas_des_fiches_sont_ignorees()
    {
        var leaderboard = LeaderboardPublisher.ParseDocument(
            """{"fields":{"players":{"arrayValue":{"values":[{"stringValue":"intrus"},{"mapValue":{"fields":{"name":{"stringValue":"Capucine"},"gamesPlayed":{"integerValue":"4"}}}},{"nullValue":null}]}}}}""");

        var player = Assert.Single(leaderboard!.Players);
        Assert.Equal("Capucine", player["name"]);
        Assert.Equal(4, leaderboard.TotalGamesPlayed);
    }

    [Fact]
    public async Task Ce_qui_est_publie_se_relit_a_l_identique()
    {
        // Aller-retour complet : le corps envoyé au commit, relu comme le renverrait Firestore.
        _firebase.Document.Then(HttpStatusCode.NotFound);
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Commit.ThenOk(Replies.CommitOk);
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players =
        [
            new Dictionary<string, object?>
            {
                ["name"] = "Zoé \"la flèche\"",
                ["gamesPlayed"] = 12,
                ["winRatio"] = 100.0,
                ["x01PPD"] = 13.25f,
                ["favoriteNumber"] = null,
                ["topNumbers"] = new List<Dictionary<string, object?>> { new() { ["value"] = 20, ["hits"] = 31 } },
            },
        ];

        await CreatePublisher().PublishAsync(players);

        using var body = System.Text.Json.JsonDocument.Parse(_firebase.Of(RequestKind.Commit)[0].Body);
        var update = body.RootElement.GetProperty("writes")[0].GetProperty("update").GetRawText();
        var back = Assert.Single(LeaderboardPublisher.ParseDocument(update)!.Players);
        Assert.Equal("Zoé \"la flèche\"", back["name"]);
        Assert.Equal(12L, back["gamesPlayed"]);
        Assert.Equal(100.0, Assert.IsType<double>(back["winRatio"]));
        Assert.Equal(13.25, back["x01PPD"]);
        Assert.Null(back["favoriteNumber"]);
        var top = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<object?>>(back["topNumbers"])));
        Assert.Equal(20L, top["value"]);
        Assert.Equal(31L, top["hits"]);
    }
}
