namespace SambarreyDart.Cloud.Leaderboard;

/// <summary>Issue d'une lecture du classement en ligne.</summary>
public enum FetchStatus
{
    /// <summary>Le document existe et a été lu.</summary>
    Found,

    /// <summary>Le document n'existe pas encore : personne n'a jamais publié.</summary>
    NotFound,

    /// <summary>Serveur non joint : pas de réseau ou délai dépassé.</summary>
    Offline,

    /// <summary>Toute autre panne : config invalide, erreur serveur, réponse illisible, annulation.</summary>
    Failed,
}

/// <summary>
/// Lecture détaillée du classement en ligne : permet de distinguer « pas encore de classement »
/// de « pas de réseau », ce que le simple <c>null</c> de
/// <see cref="ILeaderboardPublisher.FetchAsync"/> ne dit pas.
/// </summary>
public sealed record FetchResult(FetchStatus Status, RemoteLeaderboard? Leaderboard = null, string? Message = null);
