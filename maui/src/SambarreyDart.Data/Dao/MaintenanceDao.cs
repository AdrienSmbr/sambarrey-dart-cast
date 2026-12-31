using Microsoft.Data.Sqlite;
using static SambarreyDart.Data.SqliteExtensions;

namespace SambarreyDart.Data.Dao;

/// <summary>
/// Requêtes d'entretien de la base : comptage et suppression filtrée.
///
/// Les suppressions de <c>matches</c> se propagent à <c>match_players</c> et <c>throws</c> via les clés
/// étrangères ON DELETE CASCADE.
/// </summary>
public sealed class MaintenanceDao
{
    /// <summary>Le filtre commun à toutes les requêtes ; <c>{0}</c> reçoit la liste des modes.</summary>
    private const string MatchFilter =
        """
        (:allGameTypes = 1 OR gameType IN ({0}))
                  AND (:from IS NULL OR createdAt >= :from)
                  AND (:to IS NULL OR createdAt <= :to)
                  AND (:onlyCompleted = 0 OR status = 'COMPLETED')
        """;

    private readonly SqliteConnection _connection;

    public MaintenanceDao(SqliteConnection connection)
    {
        _connection = connection;
    }

    public MaintenanceDao(DartDatabase database)
        : this(database.Connection)
    {
    }

    // --- COMPTAGE (aperçu avant suppression) ---

    public int CountMatches(IReadOnlyList<string> gameTypes, int allGameTypes, long? from, long? to, int onlyCompleted) =>
        (int)Filtered(
            "SELECT COUNT(*) FROM matches WHERE {0}", gameTypes, allGameTypes, from, to, onlyCompleted, scalar: true);

    public int CountThrows(IReadOnlyList<string> gameTypes, int allGameTypes, long? from, long? to, int onlyCompleted) =>
        (int)Filtered(
            "SELECT COUNT(*) FROM throws WHERE matchId IN (SELECT id FROM matches WHERE {0})",
            gameTypes, allGameTypes, from, to, onlyCompleted, scalar: true);

    public int CountPlayers() => (int)_connection.ScalarLong("SELECT COUNT(*) FROM players");

    // --- SUPPRESSION ---

    /// <summary>Supprime les parties du filtre et rend leur nombre.</summary>
    public int DeleteMatches(IReadOnlyList<string> gameTypes, int allGameTypes, long? from, long? to, int onlyCompleted) =>
        (int)Filtered("DELETE FROM matches WHERE {0}", gameTypes, allGameTypes, from, to, onlyCompleted, scalar: false);

    /// <summary>Supprime uniquement les lancers, en gardant les parties et leurs joueurs.</summary>
    public int DeleteThrows(IReadOnlyList<string> gameTypes, int allGameTypes, long? from, long? to, int onlyCompleted) =>
        (int)Filtered(
            "DELETE FROM throws WHERE matchId IN (SELECT id FROM matches WHERE {0})",
            gameTypes, allGameTypes, from, to, onlyCompleted, scalar: false);

    public int DeleteAllPlayers() => _connection.Execute("DELETE FROM players");

    /// <summary>Joueurs qui n'apparaissent dans aucune partie.</summary>
    public int DeleteOrphanPlayers() =>
        _connection.Execute("DELETE FROM players WHERE id NOT IN (SELECT DISTINCT playerId FROM match_players)");

    /// <summary>Exécute <paramref name="template"/> avec le filtre de parties à la place de <c>{0}</c>.
    /// Rend le compte lu (<paramref name="scalar"/>) ou le nombre de lignes supprimées.</summary>
    private long Filtered(
        string template, IReadOnlyList<string> gameTypes, int allGameTypes, long? from, long? to, int onlyCompleted, bool scalar)
    {
        var parameters = new List<SqlParameter>
        {
            P(":allGameTypes", allGameTypes),
            P(":from", from),
            P(":to", to),
            P(":onlyCompleted", onlyCompleted),
        };
        var placeholders = SqliteExtensions.ExpandList(":gameTypes", gameTypes, parameters);
        var sql = string.Format(template, string.Format(MatchFilter, placeholders));
        return scalar ? _connection.ScalarLong(sql, parameters.ToArray()) : _connection.Execute(sql, parameters.ToArray());
    }
}
