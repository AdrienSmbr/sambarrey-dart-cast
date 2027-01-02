namespace SambarreyDart.Cloud.Leaderboard;

/// <summary>Issue d'une publication du classement.</summary>
public enum PublishStatus
{
    /// <summary>Le document distant a été réécrit.</summary>
    Published,

    /// <summary>
    /// Rien n'a été écrit : le classement en ligne compte plus de parties que le classement local.
    /// </summary>
    SkippedRemoteIsRicher,

    /// <summary>Serveur non joint : pas de réseau ou délai dépassé.</summary>
    Offline,

    /// <summary>Firebase a refusé l'authentification ou l'écriture (401, 403, clé invalide).</summary>
    Unauthorized,

    /// <summary>Toute autre panne : config invalide, erreur serveur, réponse illisible, annulation.</summary>
    Failed,
}
