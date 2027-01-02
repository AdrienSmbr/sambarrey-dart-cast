using System.Net;
using SambarreyDart.Cloud.Auth;
using SambarreyDart.Cloud.Tests.Support;

namespace SambarreyDart.Cloud.Tests.Auth;

public class FirebaseAnonymousAuthTests
{
    private static readonly FirebaseConfig Config = new("projet-test", "cle-test");

    private readonly FakeFirebase _firebase = new();
    private readonly FakeClock _clock = new();
    private readonly InMemoryTokenStore _store = new();

    private FirebaseAnonymousAuth CreateAuth(ITokenStore? store = null, FirebaseConfig? config = null) =>
        new(_firebase.CreateClient(), store ?? _store, config ?? Config, _clock);

    [Fact]
    public async Task Sans_jeton_conserve_un_utilisateur_anonyme_est_inscrit()
    {
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));

        var token = await CreateAuth().GetIdTokenAsync();

        Assert.Equal("id-1", token);
        var request = Assert.Single(_firebase.Requests);
        Assert.Equal(RequestKind.SignUp, request.Kind);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=cle-test", request.Url);
        Assert.Equal("application/json", request.ContentType);
        Assert.Equal("""{"returnSecureToken":true}""", request.Body);
        Assert.Null(request.Authorization);
    }

    [Fact]
    public async Task Le_refresh_token_de_l_inscription_est_conserve()
    {
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));

        await CreateAuth().GetIdTokenAsync();

        Assert.Equal("refresh-1", _store.RefreshToken);
    }

    [Fact]
    public async Task Le_jeton_d_identite_est_reutilise_tant_qu_il_n_a_pas_expire()
    {
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        var auth = CreateAuth();

        var first = await auth.GetIdTokenAsync();
        _clock.Advance(TimeSpan.FromMinutes(58));
        var second = await auth.GetIdTokenAsync();

        Assert.Equal("id-1", first);
        Assert.Equal("id-1", second);
        Assert.Single(_firebase.Requests);
    }

    [Fact]
    public async Task Un_jeton_expire_est_rafraichi_sans_nouvelle_inscription()
    {
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Refresh.ThenOk(Replies.Refresh("id-2", "refresh-2"));
        var auth = CreateAuth();

        await auth.GetIdTokenAsync();
        _clock.Advance(TimeSpan.FromMinutes(61));
        var token = await auth.GetIdTokenAsync();

        Assert.Equal("id-2", token);
        Assert.Equal([RequestKind.SignUp, RequestKind.Refresh], _firebase.Kinds);
        var refresh = _firebase.Requests[1];
        Assert.Equal(HttpMethod.Post, refresh.Method);
        Assert.Equal("https://securetoken.googleapis.com/v1/token?key=cle-test", refresh.Url);
        Assert.Equal("application/x-www-form-urlencoded", refresh.ContentType);
        Assert.Equal("grant_type=refresh_token&refresh_token=refresh-1", refresh.Body);
        Assert.Equal("refresh-2", _store.RefreshToken);
    }

    [Fact]
    public async Task Le_jeton_est_rafraichi_une_minute_avant_son_expiration()
    {
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1", expiresIn: "3600"));
        _firebase.Refresh.ThenOk(Replies.Refresh("id-2", "refresh-1"));
        var auth = CreateAuth();

        await auth.GetIdTokenAsync();
        _clock.Advance(TimeSpan.FromSeconds(3539));
        Assert.Equal("id-1", await auth.GetIdTokenAsync());
        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("id-2", await auth.GetIdTokenAsync());
    }

    [Fact]
    public async Task Le_jeton_rafraichi_est_a_son_tour_mis_en_cache()
    {
        _firebase.Refresh.ThenOk(Replies.Refresh("id-2", "refresh-2"));
        var auth = CreateAuth(new InMemoryTokenStore("refresh-1"));

        await auth.GetIdTokenAsync();
        await auth.GetIdTokenAsync();

        Assert.Single(_firebase.Requests);
    }

    [Fact]
    public async Task Au_lancement_le_refresh_token_conserve_evite_une_inscription()
    {
        var store = new InMemoryTokenStore("refresh-conserve");
        _firebase.Refresh.ThenOk(Replies.Refresh("id-9", "refresh-conserve"));

        var token = await CreateAuth(store).GetIdTokenAsync();

        Assert.Equal("id-9", token);
        Assert.Equal([RequestKind.Refresh], _firebase.Kinds);
        Assert.Equal("grant_type=refresh_token&refresh_token=refresh-conserve", _firebase.Requests[0].Body);
        Assert.Equal("refresh-conserve", store.RefreshToken);
    }

    [Fact]
    public async Task Un_refresh_token_refuse_mene_a_une_nouvelle_inscription()
    {
        var store = new InMemoryTokenStore("refresh-perime");
        _firebase.Refresh.Then(HttpStatusCode.BadRequest, Replies.Error(400, "INVALID_ARGUMENT", "TOKEN_EXPIRED"));
        _firebase.SignUp.ThenOk(Replies.SignUp("id-neuf", "refresh-neuf"));

        var token = await CreateAuth(store).GetIdTokenAsync();

        Assert.Equal("id-neuf", token);
        Assert.Equal([RequestKind.Refresh, RequestKind.SignUp], _firebase.Kinds);
        Assert.Equal("refresh-neuf", store.RefreshToken);
    }

    [Fact]
    public async Task Un_refresh_sans_nouveau_refresh_token_garde_l_ancien()
    {
        var store = new InMemoryTokenStore("refresh-1");
        _firebase.Refresh.ThenOk("""{"id_token":"id-2","expires_in":"3600"}""");

        var token = await CreateAuth(store).GetIdTokenAsync();

        Assert.Equal("id-2", token);
        Assert.Equal("refresh-1", store.RefreshToken);
    }

    [Fact]
    public async Task Reset_oublie_l_utilisateur_et_force_une_reinscription()
    {
        _firebase.SignUp
            .ThenOk(Replies.SignUp("id-1", "refresh-1"))
            .ThenOk(Replies.SignUp("id-2", "refresh-2"));
        var auth = CreateAuth();

        await auth.GetIdTokenAsync();
        await auth.ResetAsync();
        Assert.Null(_store.RefreshToken);
        var token = await auth.GetIdTokenAsync();

        Assert.Equal("id-2", token);
        Assert.Equal([RequestKind.SignUp, RequestKind.SignUp], _firebase.Kinds);
        Assert.Equal("refresh-2", _store.RefreshToken);
    }

    [Fact]
    public async Task Hors_ligne_l_inscription_echoue_en_Offline()
    {
        _firebase.SignUp.ThenThrows(new HttpRequestException("Pas de réseau"));

        var error = await Assert.ThrowsAsync<FirebaseAuthException>(() => CreateAuth().GetIdTokenAsync());

        Assert.Equal(FirebaseAuthFailure.Offline, error.Failure);
        Assert.Null(_store.RefreshToken);
    }

    [Fact]
    public async Task Hors_ligne_le_refresh_token_conserve_n_est_pas_perdu()
    {
        var store = new InMemoryTokenStore("refresh-1");
        _firebase.Refresh.ThenThrows(new HttpRequestException("Pas de réseau"));

        var error = await Assert.ThrowsAsync<FirebaseAuthException>(() => CreateAuth(store).GetIdTokenAsync());

        Assert.Equal(FirebaseAuthFailure.Offline, error.Failure);
        Assert.Equal("refresh-1", store.RefreshToken);
        Assert.Equal(0, _firebase.Count(RequestKind.SignUp));
    }

    [Fact]
    public async Task Un_delai_depasse_compte_comme_hors_ligne()
    {
        _firebase.SignUp.ThenHangs();
        var auth = CreateAuth(config: Config with { Timeout = TimeSpan.FromMilliseconds(50) });

        var error = await Assert.ThrowsAsync<FirebaseAuthException>(() => auth.GetIdTokenAsync());

        Assert.Equal(FirebaseAuthFailure.Offline, error.Failure);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, FirebaseAuthFailure.Rejected)]
    [InlineData(HttpStatusCode.Forbidden, FirebaseAuthFailure.Rejected)]
    [InlineData(HttpStatusCode.TooManyRequests, FirebaseAuthFailure.Failed)]
    [InlineData(HttpStatusCode.InternalServerError, FirebaseAuthFailure.Failed)]
    public async Task Une_inscription_refusee_par_Firebase_est_classee(HttpStatusCode status, FirebaseAuthFailure expected)
    {
        _firebase.SignUp.Then(status, Replies.Error((int)status, "ERREUR", "ADMIN_ONLY_OPERATION"));

        var error = await Assert.ThrowsAsync<FirebaseAuthException>(() => CreateAuth().GetIdTokenAsync());

        Assert.Equal(expected, error.Failure);
        Assert.Contains("ADMIN_ONLY_OPERATION", error.Message);
    }

    [Theory]
    [InlineData("ceci n'est pas du JSON")]
    [InlineData("""{"refreshToken":"refresh-1"}""")]
    [InlineData("""{"idToken":"","refreshToken":"refresh-1"}""")]
    [InlineData("[]")]
    public async Task Une_reponse_d_inscription_illisible_echoue_en_Failed(string body)
    {
        _firebase.SignUp.ThenOk(body);

        var error = await Assert.ThrowsAsync<FirebaseAuthException>(() => CreateAuth().GetIdTokenAsync());

        Assert.Equal(FirebaseAuthFailure.Failed, error.Failure);
        Assert.Null(_store.RefreshToken);
    }

    [Fact]
    public async Task Une_config_invalide_echoue_sans_aucun_appel()
    {
        var auth = CreateAuth(config: new FirebaseConfig("projet-test", ""));

        var error = await Assert.ThrowsAsync<FirebaseAuthException>(() => auth.GetIdTokenAsync());

        Assert.Equal(FirebaseAuthFailure.Failed, error.Failure);
        Assert.Empty(_firebase.Requests);
    }

    [Fact]
    public async Task Un_stockage_en_panne_n_empeche_pas_de_s_authentifier()
    {
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        _firebase.Refresh.ThenOk(Replies.Refresh("id-2", "refresh-1"));
        var auth = CreateAuth(new BrokenTokenStore());

        var first = await auth.GetIdTokenAsync();
        _clock.Advance(TimeSpan.FromHours(2));
        var second = await auth.GetIdTokenAsync();

        // Le refresh token obtenu reste en mémoire : pas de seconde inscription.
        Assert.Equal("id-1", first);
        Assert.Equal("id-2", second);
        Assert.Equal([RequestKind.SignUp, RequestKind.Refresh], _firebase.Kinds);
    }

    [Fact]
    public async Task L_annulation_de_l_appelant_remonte()
    {
        _firebase.SignUp.ThenHangs();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateAuth().GetIdTokenAsync(cancellation.Token));
    }

    [Fact]
    public async Task Deux_demandes_simultanees_n_inscrivent_qu_un_utilisateur()
    {
        _firebase.SignUp.ThenOk(Replies.SignUp("id-1", "refresh-1"));
        var auth = CreateAuth();

        var tokens = await Task.WhenAll(auth.GetIdTokenAsync(), auth.GetIdTokenAsync(), auth.GetIdTokenAsync());

        Assert.All(tokens, token => Assert.Equal("id-1", token));
        Assert.Equal(1, _firebase.Count(RequestKind.SignUp));
    }

    private sealed class BrokenTokenStore : ITokenStore
    {
        public Task<string?> LoadRefreshTokenAsync(CancellationToken ct = default) =>
            Task.FromException<string?>(new IOException("Stockage illisible"));

        public Task SaveRefreshTokenAsync(string? refreshToken, CancellationToken ct = default) =>
            Task.FromException(new IOException("Stockage plein"));
    }
}
