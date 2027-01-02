using System.Net;
using System.Text;

namespace SambarreyDart.Cloud.Tests.Support;

/// <summary>Quelle API REST une requête interceptée visait.</summary>
internal enum RequestKind
{
    Document,
    SignUp,
    Refresh,
    Commit,
}

/// <summary>Une requête interceptée, figée au moment de l'envoi.</summary>
internal sealed record RecordedRequest(
    RequestKind Kind,
    HttpMethod Method,
    string Url,
    string? Authorization,
    string? ContentType,
    string Body);

/// <summary>
/// Suite de réponses jouées dans l'ordre pour une API. La dernière reste en place : un test qui
/// ne s'intéresse pas au nombre d'appels n'a qu'une réponse à déclarer. Sans réponse déclarée,
/// tout appel est une erreur du test.
/// </summary>
internal sealed class Script
{
    private readonly Queue<Func<CancellationToken, Task<HttpResponseMessage>>> _steps = new();

    public Script Then(HttpStatusCode status, string body = "", string mediaType = "application/json")
    {
        _steps.Enqueue(_ => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, mediaType),
        }));
        return this;
    }

    public Script ThenOk(string body) => Then(HttpStatusCode.OK, body);

    public Script ThenThrows(Exception exception)
    {
        _steps.Enqueue(_ => Task.FromException<HttpResponseMessage>(exception));
        return this;
    }

    /// <summary>Le serveur ne répond jamais : seule l'annulation (délai dépassé) libère l'appel.</summary>
    public Script ThenHangs()
    {
        _steps.Enqueue(async ct =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            throw new InvalidOperationException("Inatteignable.");
        });
        return this;
    }

    public Task<HttpResponseMessage> NextAsync(RequestKind kind, CancellationToken ct)
    {
        if (_steps.Count == 0)
        {
            throw new InvalidOperationException($"Requête {kind} inattendue dans ce test.");
        }

        var step = _steps.Count == 1 ? _steps.Peek() : _steps.Dequeue();
        return step(ct);
    }
}

/// <summary>
/// Faux Firebase : intercepte tout ce que le <see cref="HttpClient"/> envoie, l'enregistre et
/// répond selon le scénario de chaque API. Aucune requête ne quitte jamais le processus de test.
/// </summary>
internal sealed class FakeFirebase : HttpMessageHandler
{
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>Lecture du document <c>leaderboard/current</c>.</summary>
    public Script Document { get; } = new();

    public Script SignUp { get; } = new();

    public Script Refresh { get; } = new();

    public Script Commit { get; } = new();

    public HttpClient CreateClient() => new(this);

    public IReadOnlyList<RecordedRequest> Of(RequestKind kind) => Requests.Where(r => r.Kind == kind).ToList();

    public int Count(RequestKind kind) => Requests.Count(r => r.Kind == kind);

    public IReadOnlyList<RequestKind> Kinds => Requests.Select(r => r.Kind).ToList();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var url = request.RequestUri!.AbsoluteUri;
        var kind = url.Contains("accounts:signUp", StringComparison.Ordinal) ? RequestKind.SignUp
            : url.Contains("/v1/token", StringComparison.Ordinal) ? RequestKind.Refresh
            : url.Contains("documents:commit", StringComparison.Ordinal) ? RequestKind.Commit
            : RequestKind.Document;

        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
        Requests.Add(new RecordedRequest(
            kind,
            request.Method,
            url,
            request.Headers.Authorization?.ToString(),
            request.Content?.Headers.ContentType?.MediaType,
            body));

        var script = kind switch
        {
            RequestKind.SignUp => SignUp,
            RequestKind.Refresh => Refresh,
            RequestKind.Commit => Commit,
            _ => Document,
        };
        return await script.NextAsync(kind, ct);
    }
}

/// <summary>Réponses types des API Google, pour les scénarios.</summary>
internal static class Replies
{
    public static string SignUp(string idToken, string refreshToken, string expiresIn = "3600") =>
        $$"""{"kind":"identitytoolkit#SignupNewUserResponse","idToken":"{{idToken}}","refreshToken":"{{refreshToken}}","expiresIn":"{{expiresIn}}","localId":"utilisateur-anonyme"}""";

    public static string Refresh(string idToken, string refreshToken, string expiresIn = "3600") =>
        $$"""{"access_token":"{{idToken}}","expires_in":"{{expiresIn}}","token_type":"Bearer","refresh_token":"{{refreshToken}}","id_token":"{{idToken}}","user_id":"utilisateur-anonyme","project_id":"123456"}""";

    public const string CommitOk =
        """{"writeResults":[{"updateTime":"2026-12-31T10:00:00.123456Z","transformResults":[{"timestampValue":"2026-12-31T10:00:00.123Z"}]}],"commitTime":"2026-12-31T10:00:00.123456Z"}""";

    public static string Error(int code, string status, string message) =>
        "{\"error\":{\"code\":" + code + ",\"message\":\"" + message + "\",\"status\":\"" + status + "\"}}";
}
