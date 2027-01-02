using System.Buffers;
using System.Net.Http.Headers;
using System.Text.Json;
using SambarreyDart.Cloud.Auth;
using SambarreyDart.Cloud.Firestore;
using SambarreyDart.Cloud.Http;

namespace SambarreyDart.Cloud.Leaderboard;

/// <summary>
/// Publie le classement sur Firestore après chaque partie terminée, pour la page web statique
/// consultable au téléphone.
///
/// Un seul document réécrit en entier à chaque fois : pas de mise à jour en cours de partie, la
/// page n'a besoin de refléter que le dernier état connu. Volontairement tolérant : Firebase mal
/// configuré ou hors ligne ne doit jamais empêcher de jouer, juste ne rien publier.
///
/// Différence avec l'ancienne app : avant d'écrire, on relit le classement en ligne et on refuse
/// de le remplacer par un classement plus pauvre. Une tablette neuve démarre avec une base vide
/// tant que l'ancienne base n'a pas été importée, et ne doit jamais écraser le classement de la
/// maison.
/// </summary>
public sealed class LeaderboardPublisher : ILeaderboardPublisher
{
    /// <summary>Chemin du document unique du classement. La page web (leaderboard/app.js) lit le même.</summary>
    public const string DocumentPath = "leaderboard/current";

    private const string UpdatedAtField = "updatedAt";
    private const string PlayersField = "players";

    /// <summary>Lectures puis écritures tentées quand un autre appareil publie en même temps.</summary>
    private const int MaxAttempts = 3;

    private readonly HttpClient _http;
    private readonly FirebaseConfig _config;
    private readonly IFirebaseTokenProvider _auth;

    public LeaderboardPublisher(HttpClient http, IFirebaseTokenProvider auth, FirebaseConfig? config = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _auth = auth ?? throw new ArgumentNullException(nameof(auth));
        _config = config ?? FirebaseConfig.Default;
    }

    /// <summary>
    /// Assemblage courant : authentification anonyme REST sur le même <see cref="HttpClient"/>,
    /// refresh token confié à <paramref name="tokenStore"/>.
    /// </summary>
    public LeaderboardPublisher(HttpClient http, ITokenStore tokenStore, FirebaseConfig? config = null)
        : this(http, new FirebaseAnonymousAuth(http, tokenStore, config), config)
    {
    }

    /// <summary>
    /// Version du classement en ligne écrite par cet appareil en dernier. Tant que c'est encore elle qui est en
    /// ligne, retirer une partie (victoire annulée, partie supprimée) peut faire baisser le total.
    /// </summary>
    public string? LastVersion { get; set; }

    public async Task<PublishResult> PublishAsync(
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players,
        bool force = false,
        CancellationToken ct = default)
    {
        try
        {
            return await PublishCoreAsync(players, force, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return PublishResult.Failed("Publication du classement annulée.");
        }
        catch (FirebaseAuthException e)
        {
            return e.Failure switch
            {
                FirebaseAuthFailure.Offline => PublishResult.Offline(e.Message),
                FirebaseAuthFailure.Rejected => PublishResult.Unauthorized(e.Message),
                _ => PublishResult.Failed(e.Message),
            };
        }
        catch (Exception e)
        {
            return PublishResult.Failed($"Publication du classement échouée : {e.Message}");
        }
    }

    public async Task<RemoteLeaderboard?> FetchAsync(CancellationToken ct = default) =>
        (await TryFetchAsync(ct).ConfigureAwait(false)).Leaderboard;

    public async Task<FetchResult> TryFetchAsync(CancellationToken ct = default)
    {
        try
        {
            return await FetchCoreAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return new FetchResult(FetchStatus.Failed, Message: "Lecture du classement en ligne annulée.");
        }
        catch (Exception e)
        {
            return new FetchResult(FetchStatus.Failed, Message: $"Lecture du classement en ligne échouée : {e.Message}");
        }
    }

    private async Task<PublishResult> PublishCoreAsync(
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players,
        bool force,
        CancellationToken ct)
    {
        if (players is null)
        {
            return PublishResult.Failed("Aucun classement à publier.");
        }

        if (!_config.IsValid)
        {
            return PublishResult.Failed("Configuration Firebase invalide.");
        }

        // Le corps est construit avant tout appel réseau : une valeur non convertible doit
        // échouer ici, pas après avoir créé un utilisateur anonyme.
        var body = BuildCommitBody(players);
        var localTotal = LeaderboardTotals.GamesPlayed(players);
        if (force)
        {
            return Remember(ToResult(await AuthorizedCommitAsync(body, ct).ConfigureAwait(false), localTotal, remoteTotal: null));
        }

        for (var attempt = 1; ; attempt++)
        {
            long? remoteTotal = null;
            var remote = await FetchCoreAsync(ct).ConfigureAwait(false);
            switch (remote.Status)
            {
                case FetchStatus.Found when remote.Leaderboard!.Version is { } version:
                    remoteTotal = remote.Leaderboard.TotalGamesPlayed;
                    // Une partie en moins, c'est au plus une de moins par joueur : au-delà, la base a été vidée.
                    var isCorrection = version == LastVersion && remoteTotal - localTotal <= players.Count;
                    if (remoteTotal > localTotal && !isCorrection)
                    {
                        return PublishResult.SkippedRemoteIsRicher(localTotal, remoteTotal.Value);
                    }

                    body = BuildCommitBody(players, writer => writer.WriteString("updateTime", version));
                    break;
                case FetchStatus.NotFound:
                    // Personne n'a encore publié : rien à protéger, sauf d'une publication simultanée.
                    body = BuildCommitBody(players, writer => writer.WriteBoolean("exists", false));
                    break;
                case FetchStatus.Offline:
                    return PublishResult.Offline(remote.Message ?? "Hors ligne.");
                default:
                    // Classement en ligne illisible : dans le doute on n'écrase rien.
                    return PublishResult.Failed(remote.Message ?? "Lecture du classement en ligne échouée : réponse illisible.");
            }

            var reply = await AuthorizedCommitAsync(body, ct).ConfigureAwait(false);
            if (IsConflict(reply) && attempt < MaxAttempts) continue;
            return Remember(ToResult(reply, localTotal, remoteTotal));
        }
    }

    private PublishResult Remember(PublishResult result)
    {
        if (result.IsPublished) LastVersion = result.Version;
        return result;
    }

    /// <summary>Le document a changé depuis sa lecture : la condition posée sur l'écriture n'est plus remplie.</summary>
    private static bool IsConflict(HttpReply reply) =>
        reply.StatusCode == 409
        || (reply.StatusCode == 400 && RestClient.ErrorField(reply.Body, "status") == "FAILED_PRECONDITION");

    /// <summary>Écrit avec le jeton courant, et une seconde fois avec un jeton neuf si Firestore le refuse.</summary>
    private async Task<HttpReply> AuthorizedCommitAsync(byte[] body, CancellationToken ct)
    {
        var idToken = await _auth.GetIdTokenAsync(ct).ConfigureAwait(false);
        var reply = await CommitAsync(body, idToken, ct).ConfigureAwait(false);

        if (reply.Reached && reply.StatusCode == 401)
        {
            // Jeton refusé (utilisateur anonyme supprimé, jeton révoqué) : on se réinscrit et on
            // retente une seule fois.
            await _auth.ResetAsync(ct).ConfigureAwait(false);
            idToken = await _auth.GetIdTokenAsync(ct).ConfigureAwait(false);
            reply = await CommitAsync(body, idToken, ct).ConfigureAwait(false);
        }

        return reply;
    }

    private static PublishResult ToResult(HttpReply reply, long localTotal, long? remoteTotal)
    {
        if (!reply.Reached)
        {
            return PublishResult.Offline($"Publication du classement impossible : {reply.TransportError}");
        }

        if (reply.StatusCode is 401 or 403)
        {
            return PublishResult.Unauthorized($"Publication du classement refusée ({RestClient.DescribeError(reply)}).");
        }

        if (!reply.IsSuccess)
        {
            return PublishResult.Failed($"Publication du classement échouée ({RestClient.DescribeError(reply)}).");
        }

        var version = ReadCommitTime(reply.Body);
        return PublishResult.Published(
            localTotal, remoteTotal, FirestoreValue.TryParseTimestamp(version, out var instant) ? instant : null) with { Version = version };
    }

    private async Task<FetchResult> FetchCoreAsync(CancellationToken ct)
    {
        if (!_config.IsValid)
        {
            return new FetchResult(FetchStatus.Failed, Message: "Configuration Firebase invalide.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, _config.DocumentUrl(DocumentPath));
        var reply = await RestClient.SendAsync(_http, request, _config.Timeout, ct).ConfigureAwait(false);

        if (!reply.Reached)
        {
            return new FetchResult(
                FetchStatus.Offline,
                Message: $"Lecture du classement en ligne impossible : {reply.TransportError}");
        }

        if (reply.StatusCode == 404)
        {
            return new FetchResult(FetchStatus.NotFound);
        }

        if (!reply.IsSuccess)
        {
            return new FetchResult(
                FetchStatus.Failed,
                Message: $"Lecture du classement en ligne échouée ({RestClient.DescribeError(reply)}).");
        }

        var leaderboard = ParseDocument(reply.Body);
        return leaderboard is null
            ? new FetchResult(FetchStatus.Failed, Message: "Lecture du classement en ligne échouée : réponse illisible.")
            : new FetchResult(FetchStatus.Found, leaderboard);
    }

    private async Task<HttpReply> CommitAsync(byte[] body, string idToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _config.CommitUrl)
        {
            Content = new ByteArrayContent(body),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", idToken);
        return await RestClient.SendAsync(_http, request, _config.Timeout, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Corps de <c>documents:commit</c> : une seule écriture qui remplace le document entier
    /// (<c>update</c> sans masque) par <c>players</c>, et pose <c>updatedAt</c> à l'heure du serveur
    /// (<c>updateTransforms</c>). C'est l'équivalent REST du <c>set()</c> avec
    /// <c>FieldValue.serverTimestamp()</c> de l'ancienne app, et ce qu'exigent les règles
    /// Firestore : les clés <c>updatedAt</c> et <c>players</c>, <c>players</c> étant une liste.
    /// </summary>
    /// <param name="players">Les joueurs, dans l'ordre du classement.</param>
    /// <param name="precondition">Écrit la condition (<c>currentDocument</c>) sans laquelle Firestore
    /// refuse l'écriture ; <c>null</c> pour écrire quoi qu'il arrive.</param>
    private byte[] BuildCommitBody(
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players, Action<Utf8JsonWriter>? precondition = null)
    {
        var buffer = new ArrayBufferWriter<byte>(4096);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("writes");
            writer.WriteStartObject();

            writer.WriteStartObject("update");
            writer.WriteString("name", _config.DocumentName(DocumentPath));
            writer.WriteStartObject("fields");
            writer.WritePropertyName(PlayersField);
            FirestoreValue.Write(writer, players);
            writer.WriteEndObject();
            writer.WriteEndObject();

            writer.WriteStartArray("updateTransforms");
            writer.WriteStartObject();
            writer.WriteString("fieldPath", UpdatedAtField);
            writer.WriteString("setToServerValue", "REQUEST_TIME");
            writer.WriteEndObject();
            writer.WriteEndArray();

            if (precondition is not null)
            {
                writer.WriteStartObject("currentDocument");
                precondition(writer);
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>
    /// Lit la réponse REST d'un document. <c>null</c> si ce n'est pas du JSON ou pas un objet ;
    /// un document sans <c>players</c> donne un classement vide.
    /// </summary>
    internal static RemoteLeaderboard? ParseDocument(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            DateTimeOffset? updatedAt = null;
            var players = new List<IReadOnlyDictionary<string, object?>>();

            if (root.TryGetProperty("fields", out var fields) && fields.ValueKind == JsonValueKind.Object)
            {
                if (fields.TryGetProperty(UpdatedAtField, out var updatedAtValue)
                    && FirestoreValue.Read(updatedAtValue) is DateTimeOffset instant)
                {
                    updatedAt = instant;
                }

                if (fields.TryGetProperty(PlayersField, out var playersValue)
                    && FirestoreValue.Read(playersValue) is IReadOnlyList<object?> list)
                {
                    foreach (var item in list)
                    {
                        if (item is IReadOnlyDictionary<string, object?> player)
                        {
                            players.Add(player);
                        }
                    }
                }
            }

            return new RemoteLeaderboard(updatedAt, players)
            {
                Version = root.TryGetProperty("updateTime", out var version) && version.ValueKind == JsonValueKind.String
                    ? version.GetString()
                    : null,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Heure de l'écriture, telle quelle : c'est aussi la version (<c>updateTime</c>) du document écrit.</summary>
    private static string? ReadCommitTime(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("commitTime", out var commitTime)
                && commitTime.ValueKind == JsonValueKind.String)
            {
                return commitTime.GetString();
            }
        }
        catch (JsonException)
        {
            // L'écriture a réussi (HTTP 2xx) : une réponse illisible ne change pas le résultat.
        }

        return null;
    }
}
