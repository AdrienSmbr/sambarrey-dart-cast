using System.Globalization;
using System.Text;
using System.Text.Json;
using SambarreyDart.Cloud.Http;

namespace SambarreyDart.Cloud.Auth;

/// <summary>
/// Authentification anonyme Firebase par les API REST (le SDK Firebase n'existe pas proprement
/// pour .NET sur iOS 12). Les règles Firestore n'acceptent que les écritures authentifiées : un
/// utilisateur anonyme suffit, comme dans l'ancienne app.
///
/// Le jeton d'identité (valable une heure) est gardé en mémoire jusqu'à son expiration ; le
/// refresh token est confié à <see cref="ITokenStore"/> pour ne pas créer un utilisateur anonyme
/// à chaque publication.
/// </summary>
public sealed class FirebaseAnonymousAuth : IFirebaseTokenProvider
{
    /// <summary>Marge avant expiration : un jeton qui expire dans la minute est déjà considéré périmé.</summary>
    internal static readonly TimeSpan ExpiryMargin = TimeSpan.FromSeconds(60);

    /// <summary>Durée de vie d'un jeton d'identité Firebase quand la réponse ne la précise pas.</summary>
    private const long DefaultLifetimeSeconds = 3600;

    private readonly HttpClient _http;
    private readonly FirebaseConfig _config;
    private readonly ITokenStore _store;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private string? _idToken;
    private DateTimeOffset _idTokenExpiresAt;
    private string? _refreshToken;
    private bool _storeLoaded;

    public FirebaseAnonymousAuth(
        HttpClient http,
        ITokenStore store,
        FirebaseConfig? config = null,
        TimeProvider? clock = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _config = config ?? FirebaseConfig.Default;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<string> GetIdTokenAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_idToken is not null && _clock.GetUtcNow() < _idTokenExpiresAt - ExpiryMargin)
            {
                return _idToken;
            }

            if (!_config.IsValid)
            {
                throw new FirebaseAuthException(FirebaseAuthFailure.Failed, "Configuration Firebase invalide.");
            }

            await LoadStoreOnceAsync(ct).ConfigureAwait(false);

            if (!string.IsNullOrEmpty(_refreshToken))
            {
                var refreshed = await RefreshAsync(_refreshToken, ct).ConfigureAwait(false);
                if (refreshed is not null)
                {
                    return refreshed;
                }

                // Refresh token refusé (utilisateur supprimé, jeton révoqué) : on repart d'un
                // nouvel utilisateur anonyme. Le jeton conservé n'est remplacé que si l'inscription réussit.
            }

            return await SignUpAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ResetAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            _idToken = null;
            _idTokenExpiresAt = default;
            _refreshToken = null;
            _storeLoaded = true;
            await SaveToStoreAsync(null, ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task LoadStoreOnceAsync(CancellationToken ct)
    {
        if (_storeLoaded)
        {
            return;
        }

        try
        {
            var stored = await _store.LoadRefreshTokenAsync(ct).ConfigureAwait(false);
            _storeLoaded = true;

            // Un jeton obtenu depuis le lancement (stockage alors illisible) est plus récent que
            // celui du stockage : il garde la priorité.
            _refreshToken ??= stored;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Stockage illisible : on fera sans pour cette fois, et on réessaiera de le lire
            // à la prochaine publication.
        }
    }

    private async Task SaveToStoreAsync(string? refreshToken, CancellationToken ct)
    {
        try
        {
            await _store.SaveRefreshTokenAsync(refreshToken, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Stockage en panne : le jeton reste en mémoire, la publication continue.
        }
    }

    /// <summary>Inscription d'un nouvel utilisateur anonyme (<c>accounts:signUp</c>).</summary>
    private async Task<string> SignUpAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _config.SignUpUrl)
        {
            Content = new StringContent("{\"returnSecureToken\":true}", Encoding.UTF8, "application/json"),
        };
        var reply = await RestClient.SendAsync(_http, request, _config.Timeout, ct).ConfigureAwait(false);
        if (!reply.Reached)
        {
            throw new FirebaseAuthException(
                FirebaseAuthFailure.Offline,
                $"Connexion anonyme Firebase impossible : {reply.TransportError}");
        }

        if (!reply.IsSuccess)
        {
            throw new FirebaseAuthException(
                IsRejection(reply.StatusCode) ? FirebaseAuthFailure.Rejected : FirebaseAuthFailure.Failed,
                $"Connexion anonyme Firebase échouée ({RestClient.DescribeError(reply)}).");
        }

        var tokens = ParseTokens(reply.Body, "idToken", "refreshToken", "expiresIn")
            ?? throw new FirebaseAuthException(
                FirebaseAuthFailure.Failed,
                "Connexion anonyme Firebase échouée : réponse illisible.");

        await AdoptAsync(tokens, ct).ConfigureAwait(false);
        return tokens.IdToken;
    }

    /// <summary>
    /// Échange le refresh token contre un nouveau jeton d'identité. Renvoie <c>null</c> quand
    /// Firebase refuse ce refresh token (400) : il faut alors se réinscrire.
    /// </summary>
    private async Task<string?> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _config.TokenUrl)
        {
            Content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("grant_type", "refresh_token"),
                new KeyValuePair<string, string>("refresh_token", refreshToken),
            }),
        };
        var reply = await RestClient.SendAsync(_http, request, _config.Timeout, ct).ConfigureAwait(false);
        if (!reply.Reached)
        {
            throw new FirebaseAuthException(
                FirebaseAuthFailure.Offline,
                $"Rafraîchissement du jeton Firebase impossible : {reply.TransportError}");
        }

        if (reply.StatusCode == 400)
        {
            return null;
        }

        if (!reply.IsSuccess)
        {
            throw new FirebaseAuthException(
                IsRejection(reply.StatusCode) ? FirebaseAuthFailure.Rejected : FirebaseAuthFailure.Failed,
                $"Rafraîchissement du jeton Firebase échoué ({RestClient.DescribeError(reply)}).");
        }

        var tokens = ParseTokens(reply.Body, "id_token", "refresh_token", "expires_in")
            ?? throw new FirebaseAuthException(
                FirebaseAuthFailure.Failed,
                "Rafraîchissement du jeton Firebase échoué : réponse illisible.");

        // Certaines réponses ne renvoient pas de nouveau refresh token : l'ancien reste valable.
        if (string.IsNullOrEmpty(tokens.RefreshToken))
        {
            tokens = tokens with { RefreshToken = refreshToken };
        }

        await AdoptAsync(tokens, ct).ConfigureAwait(false);
        return tokens.IdToken;
    }

    private async Task AdoptAsync(Tokens tokens, CancellationToken ct)
    {
        _idToken = tokens.IdToken;
        _idTokenExpiresAt = _clock.GetUtcNow() + TimeSpan.FromSeconds(tokens.LifetimeSeconds);

        if (!string.IsNullOrEmpty(tokens.RefreshToken) && tokens.RefreshToken != _refreshToken)
        {
            _refreshToken = tokens.RefreshToken;
            await SaveToStoreAsync(tokens.RefreshToken, ct).ConfigureAwait(false);
        }
    }

    private static bool IsRejection(int statusCode) => statusCode is 400 or 401 or 403;

    private static Tokens? ParseTokens(string body, string idTokenKey, string refreshTokenKey, string expiresKey)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(idTokenKey, out var idToken)
                || idToken.ValueKind != JsonValueKind.String
                || string.IsNullOrEmpty(idToken.GetString()))
            {
                return null;
            }

            string? refreshToken = null;
            if (root.TryGetProperty(refreshTokenKey, out var refresh) && refresh.ValueKind == JsonValueKind.String)
            {
                refreshToken = refresh.GetString();
            }

            // La durée arrive en chaîne ("3600") ; on tolère aussi un nombre.
            var lifetime = DefaultLifetimeSeconds;
            if (root.TryGetProperty(expiresKey, out var expires))
            {
                if (expires.ValueKind == JsonValueKind.String
                    && long.TryParse(expires.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                    && parsed > 0)
                {
                    lifetime = parsed;
                }
                else if (expires.ValueKind == JsonValueKind.Number && expires.TryGetInt64(out var number) && number > 0)
                {
                    lifetime = number;
                }
            }

            return new Tokens(idToken.GetString()!, refreshToken, lifetime);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record Tokens(string IdToken, string? RefreshToken, long LifetimeSeconds);
}
