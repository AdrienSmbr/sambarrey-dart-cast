namespace SambarreyDart.Cloud;

/// <summary>
/// Config du projet Firebase. Ce ne sont pas des secrets à protéger : Firebase sécurise via les
/// règles Firestore (firestore.rules), pas en cachant cette config, qui est de toute façon visible
/// de n'importe quel navigateur dans la page web du classement (leaderboard/firebase-config.js).
/// </summary>
public sealed record FirebaseConfig
{
    /// <summary>Identifiant du projet Firebase de la maison.</summary>
    public const string DefaultProjectId = "sambarrey-dart";

    /// <summary>Clé d'API web publique du projet (celle de la page du classement).</summary>
    public const string DefaultApiKey = "AIzaSyB84B-FNljbXeC1bDeonYIuIXIiP2eNHl8";

    /// <summary>La config web publique du projet, telle que la page du classement l'utilise.</summary>
    public static FirebaseConfig Default { get; } = new();

    public FirebaseConfig()
    {
    }

    public FirebaseConfig(string projectId, string apiKey)
    {
        ProjectId = projectId;
        ApiKey = apiKey;
    }

    public string ProjectId { get; init; } = DefaultProjectId;

    public string ApiKey { get; init; } = DefaultApiKey;

    /// <summary>Base Firestore du projet : il n'y en a qu'une, celle par défaut.</summary>
    public string DatabaseId { get; init; } = "(default)";

    /// <summary>
    /// Délai maximal d'une requête. Au-delà, on considère la tablette hors ligne : publier le
    /// classement ne doit jamais faire attendre la fin de partie.
    /// </summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Racines des API REST, surchargeables pour viser l'émulateur Firebase.</summary>
    public string FirestoreBaseUrl { get; init; } = "https://firestore.googleapis.com";

    public string IdentityToolkitBaseUrl { get; init; } = "https://identitytoolkit.googleapis.com";

    public string SecureTokenBaseUrl { get; init; } = "https://securetoken.googleapis.com";

    /// <summary>Une config sans projet ou sans clé ne peut rien publier : on ne tente alors aucun appel.</summary>
    public bool IsValid =>
        !string.IsNullOrWhiteSpace(ProjectId)
        && !string.IsNullOrWhiteSpace(ApiKey)
        && !string.IsNullOrWhiteSpace(DatabaseId)
        && Timeout > TimeSpan.Zero;

    /// <summary>Chemin de ressource de la base : <c>projects/{projet}/databases/{base}</c>.</summary>
    public string DatabasePath => $"projects/{ProjectId}/databases/{DatabaseId}";

    /// <summary>Chemin de ressource complet d'un document, tel que Firestore l'attend dans une écriture.</summary>
    public string DocumentName(string documentPath) => $"{DatabasePath}/documents/{documentPath}";

    /// <summary>URL REST de lecture d'un document.</summary>
    public string DocumentUrl(string documentPath) =>
        $"{FirestoreBaseUrl.TrimEnd('/')}/v1/{DocumentName(documentPath)}";

    /// <summary>URL REST de l'écriture groupée (<c>documents:commit</c>).</summary>
    public string CommitUrl => $"{FirestoreBaseUrl.TrimEnd('/')}/v1/{DatabasePath}/documents:commit";

    /// <summary>URL de l'inscription anonyme.</summary>
    public string SignUpUrl =>
        $"{IdentityToolkitBaseUrl.TrimEnd('/')}/v1/accounts:signUp?key={Uri.EscapeDataString(ApiKey)}";

    /// <summary>URL d'échange du refresh token contre un nouveau jeton d'identité.</summary>
    public string TokenUrl =>
        $"{SecureTokenBaseUrl.TrimEnd('/')}/v1/token?key={Uri.EscapeDataString(ApiKey)}";
}
