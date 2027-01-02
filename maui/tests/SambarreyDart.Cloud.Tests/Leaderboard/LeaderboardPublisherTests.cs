using System.Net;
using System.Text.Json;
using SambarreyDart.Cloud.Auth;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Cloud.Tests.Support;

namespace SambarreyDart.Cloud.Tests.Leaderboard;

public class LeaderboardPublisherTests
{
    private const string DocumentUrl =
        "https://firestore.googleapis.com/v1/projects/projet-test/databases/(default)/documents/leaderboard/current";

    private const string CommitUrl =
        "https://firestore.googleapis.com/v1/projects/projet-test/databases/(default)/documents:commit";

    private static readonly FirebaseConfig Config = new("projet-test", "cle-test");

    private readonly FakeFirebase _firebase = new();
    private readonly FakeClock _clock = new();
    private readonly InMemoryTokenStore _store = new();

    private LeaderboardPublisher CreatePublisher(FirebaseConfig? config = null)
    {
        var http = _firebase.CreateClient();
        var effective = config ?? Config;
        return new LeaderboardPublisher(http, new FirebaseAnonymousAuth(http, _store, effective, _clock), effective);
    }

    /// <summary>Un classement local dont les joueurs ont joué ce nombre de parties.</summary>
    private static IReadOnlyList<IReadOnlyDictionary<string, object?>> Players(params int[] gamesPlayed) =>
        gamesPlayed
            .Select((games, index) => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
            {
                ["name"] = $"Joueur {index + 1}",
                ["gamesPlayed"] = games,
            })
            .ToList();

    private void ServerAcceptsEverything()
    {
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Commit.ThenOk(Replies.CommitOk);
    }

    // ---- Forme des requêtes -------------------------------------------------------------------

    [Fact]
    public async Task La_publication_lit_le_distant_s_authentifie_puis_ecrit()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound, Replies.Error(404, "NOT_FOUND", "Document introuvable"));
        ServerAcceptsEverything();

        var result = await CreatePublisher().PublishAsync(Players(3, 1));

        Assert.Equal(PublishStatus.Published, result.Status);
        Assert.Equal([RequestKind.Document, RequestKind.SignUp, RequestKind.Commit], _firebase.Kinds);
    }

    [Fact]
    public async Task La_lecture_du_garde_fou_est_publique_sans_authentification()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.DocumentWithGames(1));
        ServerAcceptsEverything();

        await CreatePublisher().PublishAsync(Players(3));

        var read = _firebase.Requests[0];
        Assert.Equal(HttpMethod.Get, read.Method);
        Assert.Equal(DocumentUrl, read.Url);
        Assert.Null(read.Authorization);
        Assert.Equal(string.Empty, read.Body);
    }

    [Fact]
    public async Task L_ecriture_est_un_commit_authentifie_par_le_jeton_d_identite()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        ServerAcceptsEverything();

        await CreatePublisher().PublishAsync(Players(3));

        var commit = Assert.Single(_firebase.Of(RequestKind.Commit));
        Assert.Equal(HttpMethod.Post, commit.Method);
        Assert.Equal(CommitUrl, commit.Url);
        Assert.Equal("Bearer id-1", commit.Authorization);
        Assert.Equal("application/json", commit.ContentType);
    }

    [Fact]
    public async Task Le_corps_du_commit_remplace_le_document_et_pose_la_date_du_serveur()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        ServerAcceptsEverything();
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players =
        [
            new Dictionary<string, object?>
            {
                ["name"] = "Capucine",
                ["avatarColorHex"] = "#4CAF50",
                ["gamesPlayed"] = 3,
                ["winRatio"] = 66.5,
                ["duoWinRatio"] = 100.0,
                ["favoriteNumber"] = null,
                ["topNumbers"] = new List<Dictionary<string, object?>>
                {
                    new() { ["value"] = 20, ["hits"] = 7 },
                },
            },
        ];

        await CreatePublisher().PublishAsync(players);

        const string expected =
            """{"writes":[{"update":{"name":"projects/projet-test/databases/(default)/documents/leaderboard/current","fields":{"players":{"arrayValue":{"values":[{"mapValue":{"fields":{"name":{"stringValue":"Capucine"},"avatarColorHex":{"stringValue":"#4CAF50"},"gamesPlayed":{"integerValue":"3"},"winRatio":{"doubleValue":66.5},"duoWinRatio":{"doubleValue":100},"favoriteNumber":{"nullValue":null},"topNumbers":{"arrayValue":{"values":[{"mapValue":{"fields":{"value":{"integerValue":"20"},"hits":{"integerValue":"7"}}}}]}}}}}]}}}},"updateTransforms":[{"fieldPath":"updatedAt","setToServerValue":"REQUEST_TIME"}],"currentDocument":{"exists":false}}]}""";
        Assert.Equal(expected, _firebase.Of(RequestKind.Commit)[0].Body);
    }

    [Fact]
    public async Task Le_commit_satisfait_les_regles_Firestore()
    {
        // firestore.rules : clés updatedAt et players présentes, players est une liste, requête
        // authentifiée. Pas de masque : le document entier est remplacé, comme le set() d'origine.
        _firebase.Document.Then(HttpStatusCode.NotFound);
        ServerAcceptsEverything();

        await CreatePublisher().PublishAsync(Players(3, 2));

        using var body = JsonDocument.Parse(_firebase.Of(RequestKind.Commit)[0].Body);
        var write = Assert.Single(body.RootElement.GetProperty("writes").EnumerateArray());
        Assert.False(write.TryGetProperty("updateMask", out _));

        var fields = write.GetProperty("update").GetProperty("fields");
        Assert.Equal(["players"], fields.EnumerateObject().Select(p => p.Name));
        Assert.Equal(2, fields.GetProperty("players").GetProperty("arrayValue").GetProperty("values").GetArrayLength());

        var transform = Assert.Single(write.GetProperty("updateTransforms").EnumerateArray());
        Assert.Equal("updatedAt", transform.GetProperty("fieldPath").GetString());
        Assert.Equal("REQUEST_TIME", transform.GetProperty("setToServerValue").GetString());
    }

    [Fact]
    public async Task Un_classement_vide_publie_une_liste_vide()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        ServerAcceptsEverything();

        var result = await CreatePublisher().PublishAsync(Players());

        Assert.Equal(PublishStatus.Published, result.Status);
        Assert.Contains("""{"players":{"arrayValue":{"values":[]}}}""", _firebase.Of(RequestKind.Commit)[0].Body);
    }

    [Fact]
    public async Task Le_resultat_publie_porte_les_totaux_et_l_heure_du_serveur()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.DocumentWithGames(2, 1));
        ServerAcceptsEverything();

        var result = await CreatePublisher().PublishAsync(Players(3, 2));

        Assert.True(result.IsPublished);
        Assert.Null(result.Message);
        Assert.Equal(5, result.LocalGamesPlayed);
        Assert.Equal(3, result.RemoteGamesPlayed);
        Assert.Equal(new DateTimeOffset(2026, 12, 31, 10, 0, 0, 123, 456, TimeSpan.Zero), result.CommitTime);
    }

    // ---- Jeton : inscription, réutilisation, rafraîchissement ---------------------------------

    [Fact]
    public async Task Deux_publications_de_suite_n_inscrivent_qu_un_utilisateur_anonyme()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        ServerAcceptsEverything();
        var publisher = CreatePublisher();

        await publisher.PublishAsync(Players(3));
        await publisher.PublishAsync(Players(4));

        Assert.Equal(1, _firebase.Count(RequestKind.SignUp));
        Assert.Equal(0, _firebase.Count(RequestKind.Refresh));
        Assert.All(_firebase.Of(RequestKind.Commit), commit => Assert.Equal("Bearer id-1", commit.Authorization));
    }

    [Fact]
    public async Task Une_publication_apres_expiration_rafraichit_le_jeton()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        ServerAcceptsEverything();
        _firebase.Refresh.ThenOk(Replies.Refresh("id-2", "refresh-2"));
        var publisher = CreatePublisher();

        await publisher.PublishAsync(Players(3));
        _clock.Advance(TimeSpan.FromHours(3));
        var result = await publisher.PublishAsync(Players(4));

        Assert.Equal(PublishStatus.Published, result.Status);
        Assert.Equal(1, _firebase.Count(RequestKind.SignUp));
        Assert.Equal(1, _firebase.Count(RequestKind.Refresh));
        Assert.Equal(["Bearer id-1", "Bearer id-2"], _firebase.Of(RequestKind.Commit).Select(c => c.Authorization));
        Assert.Equal("refresh-2", _store.RefreshToken);
    }

    [Fact]
    public async Task Le_constructeur_courant_assemble_l_authentification_anonyme()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        _firebase.Refresh.ThenOk(Replies.Refresh("id-7", "refresh-conserve"));
        _firebase.Commit.ThenOk(Replies.CommitOk);
        var publisher = new LeaderboardPublisher(
            _firebase.CreateClient(),
            new InMemoryTokenStore("refresh-conserve"),
            Config);

        var result = await publisher.PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Published, result.Status);
        Assert.Equal([RequestKind.Document, RequestKind.Refresh, RequestKind.Commit], _firebase.Kinds);
        Assert.Equal("Bearer id-7", _firebase.Of(RequestKind.Commit)[0].Authorization);
    }

    // ---- Garde-fou : ne jamais écraser un classement plus riche -------------------------------

    [Fact]
    public async Task Un_distant_plus_riche_n_est_pas_ecrase()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.Document());

        var result = await CreatePublisher().PublishAsync(Players(5, 4));

        Assert.Equal(PublishStatus.SkippedRemoteIsRicher, result.Status);
        Assert.False(result.IsPublished);
        Assert.Equal(9, result.LocalGamesPlayed);
        Assert.Equal(LeaderboardFixture.TotalGamesPlayed, result.RemoteGamesPlayed);
        Assert.NotNull(result.Message);
        // Ni inscription anonyme ni écriture : la lecture seule a suffi à décider.
        Assert.Equal([RequestKind.Document], _firebase.Kinds);
    }

    [Fact]
    public async Task Une_base_locale_vide_n_ecrase_pas_le_classement_de_la_maison()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.Document());

        var result = await CreatePublisher().PublishAsync(Players());

        Assert.Equal(PublishStatus.SkippedRemoteIsRicher, result.Status);
        Assert.Equal(0, result.LocalGamesPlayed);
        Assert.Equal(LeaderboardFixture.TotalGamesPlayed, result.RemoteGamesPlayed);
        Assert.Equal(0, _firebase.Count(RequestKind.Commit));
    }

    [Fact]
    public async Task Un_distant_plus_riche_d_une_seule_partie_suffit_a_bloquer()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.DocumentWithGames(6, 4));

        var result = await CreatePublisher().PublishAsync(Players(5, 4));

        Assert.Equal(PublishStatus.SkippedRemoteIsRicher, result.Status);
        Assert.Equal(9, result.LocalGamesPlayed);
        Assert.Equal(10, result.RemoteGamesPlayed);
    }

    /// <summary>Victoire publiée puis annulée : le classement corrigé doit partir, mais une base vidée jamais.</summary>
    [Theory]
    [InlineData("2026-12-31T10:00:00.123456Z", 5, PublishStatus.Published)]
    [InlineData("2026-12-31T10:00:00.123456Z", 0, PublishStatus.SkippedRemoteIsRicher)]
    [InlineData("2026-12-31T11:00:00.000000Z", 5, PublishStatus.SkippedRemoteIsRicher)]
    public async Task Une_partie_retiree_ne_se_publie_que_sur_notre_propre_classement(string versionOnline, int gamesLeft, PublishStatus expected)
    {
        _firebase.Document.ThenOk(LeaderboardFixture.DocumentWithGames(5, 3));
        _firebase.Document.ThenOk(LeaderboardFixture.DocumentWithGames(6, 4).Replace("2026-09-01T18:30:15.301575Z", versionOnline));
        ServerAcceptsEverything();
        var publisher = CreatePublisher();
        Assert.True((await publisher.PublishAsync(Players(6, 4))).IsPublished);

        var result = await publisher.PublishAsync(Players(gamesLeft, 3));

        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public async Task Un_distant_egal_est_remplace()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.DocumentWithGames(7, 2));
        ServerAcceptsEverything();

        var result = await CreatePublisher().PublishAsync(Players(5, 4));

        Assert.Equal(PublishStatus.Published, result.Status);
        Assert.Equal(9, result.LocalGamesPlayed);
        Assert.Equal(9, result.RemoteGamesPlayed);
        Assert.Equal(1, _firebase.Count(RequestKind.Commit));
    }

    [Fact]
    public async Task Un_distant_plus_pauvre_est_remplace()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.DocumentWithGames(5, 3));
        ServerAcceptsEverything();

        var result = await CreatePublisher().PublishAsync(Players(5, 4));

        Assert.Equal(PublishStatus.Published, result.Status);
        Assert.Equal(8, result.RemoteGamesPlayed);
        Assert.Equal(1, _firebase.Count(RequestKind.Commit));
    }

    [Fact]
    public async Task Un_document_absent_laisse_publier()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound, Replies.Error(404, "NOT_FOUND", "Document introuvable"));
        ServerAcceptsEverything();

        var result = await CreatePublisher().PublishAsync(Players());

        Assert.Equal(PublishStatus.Published, result.Status);
        Assert.Equal(0, result.LocalGamesPlayed);
        Assert.Null(result.RemoteGamesPlayed);
    }

    [Fact]
    public async Task Un_document_distant_sans_joueurs_laisse_publier()
    {
        _firebase.Document.ThenOk("""{"name":"projects/projet-test/databases/(default)/documents/leaderboard/current","fields":{},"updateTime":"2026-09-01T18:30:15.301575Z"}""");
        ServerAcceptsEverything();

        var result = await CreatePublisher().PublishAsync(Players(1));

        Assert.Equal(PublishStatus.Published, result.Status);
        Assert.Equal(0, result.RemoteGamesPlayed);
    }

    [Fact]
    public async Task Force_ecrit_meme_si_le_distant_est_plus_riche()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.Document());
        ServerAcceptsEverything();

        var result = await CreatePublisher().PublishAsync(Players(1), force: true);

        Assert.Equal(PublishStatus.Published, result.Status);
        Assert.Equal(1, result.LocalGamesPlayed);
        Assert.Null(result.RemoteGamesPlayed);
        Assert.DoesNotContain("currentDocument", _firebase.Of(RequestKind.Commit)[0].Body);
        // Publication forcée : le distant n'est même pas lu.
        Assert.Equal([RequestKind.SignUp, RequestKind.Commit], _firebase.Kinds);
    }

    [Fact]
    public async Task L_ecriture_ne_vaut_que_pour_la_version_lue()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.DocumentWithGames(5));
        ServerAcceptsEverything();

        await CreatePublisher().PublishAsync(Players(6));

        Assert.EndsWith(
            "\"currentDocument\":{\"updateTime\":\"2026-09-01T18:30:15.301575Z\"}}]}",
            _firebase.Of(RequestKind.Commit)[0].Body);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "FAILED_PRECONDITION")]
    [InlineData(HttpStatusCode.Conflict, "ALREADY_EXISTS")]
    public async Task Un_classement_plus_riche_publie_entre_lecture_et_ecriture_n_est_pas_ecrase(
        HttpStatusCode refusal, string status)
    {
        _firebase.Document
            .ThenOk(LeaderboardFixture.DocumentWithGames(5))
            .ThenOk(LeaderboardFixture.DocumentWithGames(7));
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Commit.Then(refusal, Replies.Error((int)refusal, status, "Version périmée"));

        var result = await CreatePublisher().PublishAsync(Players(6));

        Assert.Equal(PublishStatus.SkippedRemoteIsRicher, result.Status);
        Assert.Equal(7, result.RemoteGamesPlayed);
        Assert.Equal(1, _firebase.Count(RequestKind.Commit));
    }

    [Fact]
    public async Task Un_classement_encore_plus_pauvre_apres_un_conflit_est_remplace()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.DocumentWithGames(5));
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Commit
            .Then(HttpStatusCode.BadRequest, Replies.Error(400, "FAILED_PRECONDITION", "Version périmée"))
            .ThenOk(Replies.CommitOk);

        var result = await CreatePublisher().PublishAsync(Players(6));

        Assert.Equal(PublishStatus.Published, result.Status);
        Assert.Equal(2, _firebase.Count(RequestKind.Document));
    }

    [Fact]
    public async Task Un_conflit_qui_dure_finit_par_un_echec()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.DocumentWithGames(5));
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Commit.Then(HttpStatusCode.BadRequest, Replies.Error(400, "FAILED_PRECONDITION", "Version périmée"));

        var result = await CreatePublisher().PublishAsync(Players(6));

        Assert.Equal(PublishStatus.Failed, result.Status);
        Assert.Equal(3, _firebase.Count(RequestKind.Commit));
    }

    [Fact]
    public async Task Sans_force_le_meme_classement_est_bloque()
    {
        _firebase.Document.ThenOk(LeaderboardFixture.Document());
        ServerAcceptsEverything();

        var result = await CreatePublisher().PublishAsync(Players(1), force: false);

        Assert.Equal(PublishStatus.SkippedRemoteIsRicher, result.Status);
        Assert.Equal(0, _firebase.Count(RequestKind.Commit));
    }

    [Theory]
    [InlineData("ceci n'est pas du JSON")]
    [InlineData("[1,2,3]")]
    [InlineData("{}")]
    [InlineData("")]
    public async Task Un_distant_illisible_bloque_l_ecriture_dans_le_doute(string body)
    {
        _firebase.Document.ThenOk(body);
        ServerAcceptsEverything();

        var result = await CreatePublisher().PublishAsync(Players(50));

        Assert.Equal(PublishStatus.Failed, result.Status);
        Assert.Equal([RequestKind.Document], _firebase.Kinds);
    }

    [Fact]
    public async Task Une_erreur_serveur_a_la_lecture_bloque_l_ecriture()
    {
        _firebase.Document.Then(HttpStatusCode.ServiceUnavailable, Replies.Error(503, "UNAVAILABLE", "Service indisponible"));
        ServerAcceptsEverything();

        var result = await CreatePublisher().PublishAsync(Players(50));

        Assert.Equal(PublishStatus.Failed, result.Status);
        Assert.Contains("503", result.Message);
        Assert.Equal(0, _firebase.Count(RequestKind.Commit));
    }

    // ---- Tolérance aux pannes : jamais d'exception vers l'appelant ----------------------------

    [Fact]
    public async Task Hors_ligne_des_la_lecture_rien_n_est_tente()
    {
        _firebase.Document.ThenThrows(new HttpRequestException("Pas de réseau"));

        var result = await CreatePublisher().PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Offline, result.Status);
        Assert.Contains("Pas de réseau", result.Message);
        Assert.Equal([RequestKind.Document], _firebase.Kinds);
    }

    [Fact]
    public async Task Un_delai_depasse_a_la_lecture_compte_comme_hors_ligne()
    {
        _firebase.Document.ThenHangs();
        var publisher = CreatePublisher(Config with { Timeout = TimeSpan.FromMilliseconds(50) });

        var result = await publisher.PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Offline, result.Status);
    }

    [Fact]
    public async Task Le_delai_propre_du_HttpClient_compte_aussi_comme_hors_ligne()
    {
        _firebase.Document.ThenThrows(new TaskCanceledException("HttpClient.Timeout", new TimeoutException()));

        var result = await CreatePublisher().PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Offline, result.Status);
    }

    [Fact]
    public async Task Hors_ligne_a_l_inscription_anonyme()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        _firebase.SignUp.ThenThrows(new HttpRequestException("Connexion coupée"));

        var result = await CreatePublisher().PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Offline, result.Status);
        Assert.Equal(0, _firebase.Count(RequestKind.Commit));
    }

    [Fact]
    public async Task Hors_ligne_a_l_ecriture()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Commit.ThenThrows(new IOException("Connexion coupée"));

        var result = await CreatePublisher().PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Offline, result.Status);
    }

    [Fact]
    public async Task Un_delai_depasse_a_l_ecriture_compte_comme_hors_ligne()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Commit.ThenHangs();
        var publisher = CreatePublisher(Config with { Timeout = TimeSpan.FromMilliseconds(50) });

        var result = await publisher.PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Offline, result.Status);
    }

    [Fact]
    public async Task Un_401_a_l_ecriture_declenche_une_reinscription_puis_un_second_essai()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        _firebase.SignUp
            .ThenOk(Replies.SignUp("id-revoque", "refresh-revoque"))
            .ThenOk(Replies.SignUp("id-neuf", "refresh-neuf"));
        _firebase.Commit
            .Then(HttpStatusCode.Unauthorized, Replies.Error(401, "UNAUTHENTICATED", "Jeton refusé"))
            .ThenOk(Replies.CommitOk);

        var result = await CreatePublisher().PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Published, result.Status);
        Assert.Equal(
            [RequestKind.Document, RequestKind.SignUp, RequestKind.Commit, RequestKind.SignUp, RequestKind.Commit],
            _firebase.Kinds);
        Assert.Equal(["Bearer id-revoque", "Bearer id-neuf"], _firebase.Of(RequestKind.Commit).Select(c => c.Authorization));
        Assert.Equal("refresh-neuf", _store.RefreshToken);
    }

    [Fact]
    public async Task Un_401_persistant_donne_Unauthorized_apres_un_seul_second_essai()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Commit.Then(HttpStatusCode.Unauthorized, Replies.Error(401, "UNAUTHENTICATED", "Jeton refusé"));

        var result = await CreatePublisher().PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Unauthorized, result.Status);
        Assert.Contains("Jeton refusé", result.Message);
        Assert.Equal(2, _firebase.Count(RequestKind.Commit));
        Assert.Equal(2, _firebase.Count(RequestKind.SignUp));
    }

    [Fact]
    public async Task Un_403_des_regles_Firestore_donne_Unauthorized_sans_second_essai()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Commit.Then(HttpStatusCode.Forbidden, Replies.Error(403, "PERMISSION_DENIED", "Missing or insufficient permissions."));

        var result = await CreatePublisher().PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Unauthorized, result.Status);
        Assert.Contains("Missing or insufficient permissions.", result.Message);
        Assert.Equal(1, _firebase.Count(RequestKind.Commit));
        Assert.Equal(1, _firebase.Count(RequestKind.SignUp));
    }

    [Fact]
    public async Task Une_inscription_anonyme_refusee_donne_Unauthorized()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        _firebase.SignUp.Then(HttpStatusCode.BadRequest, Replies.Error(400, "INVALID_ARGUMENT", "API key not valid. Please pass a valid API key."));

        var result = await CreatePublisher().PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Unauthorized, result.Status);
        Assert.Contains("API key not valid", result.Message);
        Assert.Equal(0, _firebase.Count(RequestKind.Commit));
    }

    [Fact]
    public async Task Une_reponse_d_inscription_en_JSON_invalide_donne_Failed()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        _firebase.SignUp.ThenOk("<html>portail captif</html>");

        var result = await CreatePublisher().PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Failed, result.Status);
        Assert.Equal(0, _firebase.Count(RequestKind.Commit));
    }

    [Fact]
    public async Task Une_erreur_serveur_a_l_ecriture_donne_Failed()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Commit.Then(HttpStatusCode.InternalServerError, "erreur interne", "text/plain");

        var result = await CreatePublisher().PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Failed, result.Status);
        Assert.Contains("500", result.Message);
    }

    [Fact]
    public async Task Une_reponse_de_commit_illisible_reste_une_publication_reussie()
    {
        _firebase.Document.Then(HttpStatusCode.NotFound);
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Commit.ThenOk("pas du JSON");

        var result = await CreatePublisher().PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Published, result.Status);
        Assert.Null(result.CommitTime);
    }

    [Theory]
    [InlineData("", "cle-test")]
    [InlineData("projet-test", "")]
    public async Task Une_config_invalide_donne_Failed_sans_aucun_appel(string projectId, string apiKey)
    {
        var result = await CreatePublisher(new FirebaseConfig(projectId, apiKey)).PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Failed, result.Status);
        Assert.Equal("Configuration Firebase invalide.", result.Message);
        Assert.Empty(_firebase.Requests);
    }

    [Fact]
    public async Task Une_valeur_non_convertible_donne_Failed_sans_aucun_appel()
    {
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players =
        [
            new Dictionary<string, object?> { ["name"] = "Capucine", ["gamesPlayed"] = 3, ["id"] = Guid.NewGuid() },
        ];

        var result = await CreatePublisher().PublishAsync(players);

        Assert.Equal(PublishStatus.Failed, result.Status);
        Assert.Empty(_firebase.Requests);
    }

    [Fact]
    public async Task Un_classement_null_donne_Failed_sans_exception()
    {
        var result = await CreatePublisher().PublishAsync(null!);

        Assert.Equal(PublishStatus.Failed, result.Status);
        Assert.Empty(_firebase.Requests);
    }

    [Fact]
    public async Task L_annulation_de_l_appelant_donne_Failed_sans_exception()
    {
        _firebase.Document.ThenHangs();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        var result = await CreatePublisher().PublishAsync(Players(3), ct: cancellation.Token);

        Assert.Equal(PublishStatus.Failed, result.Status);
        Assert.Contains("annulée", result.Message);
    }

    [Fact]
    public async Task Une_panne_imprevue_du_transport_donne_Failed_sans_exception()
    {
        _firebase.Document.ThenThrows(new InvalidOperationException("Gestionnaire HTTP en panne"));

        var result = await CreatePublisher().PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Failed, result.Status);
        Assert.Contains("Gestionnaire HTTP en panne", result.Message);
    }

    [Fact]
    public async Task Apres_une_panne_la_publication_suivante_repart_normalement()
    {
        _firebase.Document
            .ThenThrows(new HttpRequestException("Pas de réseau"))
            .Then(HttpStatusCode.NotFound);
        ServerAcceptsEverything();
        var publisher = CreatePublisher();

        var offline = await publisher.PublishAsync(Players(3));
        var online = await publisher.PublishAsync(Players(3));

        Assert.Equal(PublishStatus.Offline, offline.Status);
        Assert.Equal(PublishStatus.Published, online.Status);
    }
}
