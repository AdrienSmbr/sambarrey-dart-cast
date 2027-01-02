namespace SambarreyDart.Cloud.Auth;

/// <summary>Pourquoi l'authentification anonyme n'a pas abouti.</summary>
public enum FirebaseAuthFailure
{
    /// <summary>Serveur non joint : pas de réseau ou délai dépassé.</summary>
    Offline,

    /// <summary>Firebase a refusé : clé d'API invalide ou restreinte, connexion anonyme désactivée...</summary>
    Rejected,

    /// <summary>Toute autre panne : erreur serveur, réponse illisible, config invalide.</summary>
    Failed,
}

/// <summary>
/// Échec de l'authentification anonyme. <see cref="Leaderboard.LeaderboardPublisher"/> l'attrape toujours :
/// elle ne remonte qu'à qui appelle <see cref="FirebaseAnonymousAuth"/> directement.
/// </summary>
public sealed class FirebaseAuthException : Exception
{
    public FirebaseAuthException(FirebaseAuthFailure failure, string message)
        : base(message)
    {
        Failure = failure;
    }

    public FirebaseAuthFailure Failure { get; }
}
