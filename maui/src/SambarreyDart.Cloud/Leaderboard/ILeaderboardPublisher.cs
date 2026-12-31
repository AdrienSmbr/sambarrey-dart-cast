namespace SambarreyDart.Cloud.Leaderboard;

/// <summary>
/// Publie le classement sur Firestore après chaque partie terminée, pour la page web statique
/// consultable au téléphone, et relit ce classement en ligne.
/// </summary>
public interface ILeaderboardPublisher
{
    /// <summary>
    /// Réécrit le document <c>leaderboard/current</c> en entier avec ces joueurs (un dictionnaire
    /// par joueur, dans l'ordre du classement) et la date du serveur.
    ///
    /// Garde-fou : le classement en ligne est lu d'abord ; s'il compte strictement plus de parties
    /// jouées que <paramref name="players"/>, rien n'est écrit et le résultat est
    /// <see cref="PublishStatus.SkippedRemoteIsRicher"/>. Exception : une partie retirée d'un classement que cet
    /// appareil a lui-même publié en dernier. <paramref name="force"/> passe outre.
    ///
    /// Ne lève jamais d'exception : hors ligne, refus, panne, tout revient dans le résultat.
    /// </summary>
    Task<PublishResult> PublishAsync(
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players,
        bool force = false,
        CancellationToken ct = default);

    /// <summary>
    /// Lit le classement en ligne (lecture publique, sans authentification). <c>null</c> si le
    /// document n'existe pas ou n'a pas pu être lu. Ne lève jamais d'exception.
    /// </summary>
    Task<RemoteLeaderboard?> FetchAsync(CancellationToken ct = default);

    /// <summary>
    /// Comme <see cref="FetchAsync"/>, mais dit pourquoi il n'y a pas de classement : document
    /// absent, hors ligne ou panne. Ne lève jamais d'exception.
    /// </summary>
    Task<FetchResult> TryFetchAsync(CancellationToken ct = default);
}
