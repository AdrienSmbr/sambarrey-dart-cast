using SambarreyDart.Data.Stats;

namespace SambarreyDart.Data;

/// <summary>
/// Les lectures de statistiques du dépôt : le classement et le décompte des chiffres touchés.
///
/// Ce sont des lectures ponctuelles, là où l'ancienne app exposait des <c>Flow</c> : qui veut
/// rester à jour s'abonne à <see cref="Changed"/> et relit quand une des
/// <see cref="StatisticsTables"/> a bougé.
/// </summary>
public sealed partial class DartRepository
{
    /// <summary>
    /// Les tables dont dépendent les statistiques : un changement sur l'une d'elles
    /// peut déplacer n'importe quel chiffre du classement.
    /// </summary>
    public static IReadOnlyCollection<string> StatisticsTables { get; } =
        [DartTables.Players, DartTables.Matches, DartTables.MatchPlayers, DartTables.Throws];

    /// <summary>Derniers résultats, valables jusqu'à la prochaine écriture : le calcul relit tous les lancers.
    /// Lus et écrits sous le verrou de la base.</summary>
    private IReadOnlyList<PlayerStatAggregate>? _leaderboard;
    private IReadOnlyList<PlayerNumberHits>? _numberHits;

    /// <summary>À appeler sous le verrou de la base.</summary>
    private void ForgetStatistics()
    {
        _leaderboard = null;
        _numberHits = null;
    }

    // ---------------------------------------------------------- STATISTIQUES

    /// <summary>Le classement : un agrégat par joueur, déjà trié, fiches jamais jouées comprises.</summary>
    public Task<IReadOnlyList<PlayerStatAggregate>> GetLeaderboardAsync() =>
        ReadAsync(connection => _leaderboard ??= new StatDao(connection).GetLeaderboardStats());

    /// <summary>Le décompte des chiffres touchés, joueur par joueur (chiffres favoris).</summary>
    public Task<IReadOnlyList<PlayerNumberHits>> GetNumberHitsAsync() =>
        ReadAsync(connection => _numberHits ??= new StatDao(connection).GetNumberHits());
}
