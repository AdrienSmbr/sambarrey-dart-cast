using Microsoft.Data.Sqlite;
using SambarreyDart.Data.Stats;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests.Stats;

/// <summary>Bilan Killer d'un joueur sur une partie, figé à sa clôture.</summary>
public readonly record struct KillerBilan(int Eliminations, bool WasEliminated);

/// <summary>
/// Base des tests de statistiques qui passent par une vraie base.
///
/// Les requêtes tournent pour de vrai sur un SQLite complet, telles qu'elles
/// tourneront sur la tablette. La base vit en mémoire et est recréée à chaque
/// test : aucun état ne fuit d'un test à l'autre, et rien ne traîne sur le disque.
///
/// Les écritures sont faites ici en SQL direct, avec les mêmes instructions que
/// l'ancienne app (création, lancers, clôture, réouverture) : ces tests ne
/// dépendent ainsi que du schéma et de <see cref="StatDao"/>.
/// </summary>
public abstract class StatsDatabaseTest : IDisposable
{
    protected StatsDatabaseTest()
    {
        Db = DartDatabase.OpenInMemory();
        Dao = new StatDao(Db);
    }

    protected DartDatabase Db { get; }

    protected StatDao Dao { get; }

    public void Dispose()
    {
        Db.Dispose();
        GC.SuppressFinalize(this);
    }

    // ------------------------------------------------------------- RACCOURCIS

    protected long AddPlayer(string name, string color = "#FFFF6D00") =>
        Insert(
            "INSERT INTO players (name, avatarColorHex, createdAt, turnAnnouncement) VALUES ($name, $color, $now, NULL)",
            ("$name", name), ("$color", color), ("$now", Timestamps.Now()));

    /// <summary>Crée une partie en cours et sa composition, comme l'écran Nouvelle partie.</summary>
    /// <param name="teamByPlayerId">Composition des équipes pour les modes duo. Vide pour les modes individuels.</param>
    protected long CreateMatch(
        GameType gameType,
        int startingScore,
        bool doubleOut,
        IReadOnlyList<long> playerIds,
        IReadOnlyDictionary<long, int>? teamByPlayerId = null)
    {
        var matchId = Insert(
            """
            INSERT INTO matches (gameType, startingScore, doubleOut, status, winnerPlayerId, createdAt, endedAt)
            VALUES ($gameType, $startingScore, $doubleOut, 'IN_PROGRESS', NULL, $now, NULL)
            """,
            ("$gameType", gameType.StorageName()),
            ("$startingScore", startingScore),
            ("$doubleOut", doubleOut ? 1 : 0),
            ("$now", Timestamps.Now()));

        for (var index = 0; index < playerIds.Count; index++)
        {
            var playerId = playerIds[index];
            var teamNumber = teamByPlayerId is not null && teamByPlayerId.TryGetValue(playerId, out var team) ? team : 0;
            Execute(
                """
                INSERT INTO match_players (matchId, playerId, orderPosition, finalScore, isWinner,
                    killerTargetNumber, teamNumber, finalRank, killerEliminations, wasEliminated)
                VALUES ($matchId, $playerId, $orderPosition, 0, 0, 0, $teamNumber, 0, 0, 0)
                """,
                ("$matchId", matchId),
                ("$playerId", playerId),
                ("$orderPosition", index + 1),
                ("$teamNumber", teamNumber));
        }

        return matchId;
    }

    protected void SetKillerTargetNumber(long matchId, long playerId, int targetNumber) =>
        Execute(
            "UPDATE match_players SET killerTargetNumber = $targetNumber WHERE matchId = $matchId AND playerId = $playerId",
            ("$targetNumber", targetNumber), ("$matchId", matchId), ("$playerId", playerId));

    /// <summary>Joue une volée complète pour un joueur.</summary>
    /// <param name="darts">Couples (valeur de base, multiplicateur).</param>
    protected void PlayTurn(
        long matchId,
        long playerId,
        int turnIndex,
        IReadOnlyList<(int BaseValue, int Multiplier)> darts,
        bool isBust = false)
    {
        for (var index = 0; index < darts.Count; index++)
        {
            // Comme en vrai : seule la fléchette qui fait dépasser porte le
            // drapeau, les précédentes de la volée restent « normales » en
            // base. Marquer les trois rendait les requêtes faussement
            // simples à satisfaire : c'est justement cette forme-là qu'elles
            // doivent savoir interpréter.
            var bust = isBust && index == darts.Count - 1;
            Execute(
                """
                INSERT INTO throws (matchId, playerId, legIndex, turnIndex, dartIndex, baseValue, multiplier, isBust, timestamp)
                VALUES ($matchId, $playerId, 1, $turnIndex, $dartIndex, $baseValue, $multiplier, $isBust, $now)
                """,
                ("$matchId", matchId),
                ("$playerId", playerId),
                ("$turnIndex", turnIndex),
                ("$dartIndex", index + 1),
                ("$baseValue", darts[index].BaseValue),
                ("$multiplier", darts[index].Multiplier),
                ("$isBust", bust ? 1 : 0),
                ("$now", Timestamps.Now()));
        }
    }

    /// <summary>
    /// Clôture la partie et fige tout ce qui ne serait plus recalculable après,
    /// exactement comme le dépôt de l'ancienne app.
    /// </summary>
    protected void CompleteMatch(
        long matchId,
        long winnerId,
        int finalScore,
        IReadOnlyDictionary<long, int>? finalRanks = null,
        IReadOnlyDictionary<long, KillerBilan>? killerOutcomes = null)
    {
        Execute(
            "UPDATE matches SET status = 'COMPLETED', winnerPlayerId = $winnerId, endedAt = $endedAt WHERE id = $matchId",
            ("$winnerId", winnerId), ("$endedAt", Timestamps.Now()), ("$matchId", matchId));

        foreach (var (playerId, rank) in finalRanks ?? new Dictionary<long, int>())
        {
            Execute(
                "UPDATE match_players SET finalRank = $rank WHERE matchId = $matchId AND playerId = $playerId",
                ("$rank", rank), ("$matchId", matchId), ("$playerId", playerId));
        }

        foreach (var (playerId, outcome) in killerOutcomes ?? new Dictionary<long, KillerBilan>())
        {
            Execute(
                """
                UPDATE match_players
                SET killerEliminations = $eliminations, wasEliminated = $wasEliminated
                WHERE matchId = $matchId AND playerId = $playerId
                """,
                ("$eliminations", outcome.Eliminations),
                ("$wasEliminated", outcome.WasEliminated ? 1 : 0),
                ("$matchId", matchId),
                ("$playerId", playerId));
        }

        // En duo, l'équipe entière gagne : sans ça le coéquipier qui n'a pas lancé
        // la fléchette gagnante n'aurait aucune victoire à son compteur.
        var winners = (finalRanks ?? new Dictionary<long, int>())
            .Where(entry => entry.Value == 1)
            .Select(entry => entry.Key)
            .ToList();
        if (winners.Count == 0) winners.Add(winnerId);

        foreach (var playerId in winners)
        {
            Execute(
                "UPDATE match_players SET isWinner = 1, finalScore = $finalScore WHERE matchId = $matchId AND playerId = $winnerId",
                ("$finalScore", finalScore), ("$matchId", matchId), ("$winnerId", playerId));
        }
    }

    /// <summary>Partie complète prête à l'emploi : créée, jouée nulle part, puis close.</summary>
    protected long CompletedMatch(
        GameType gameType,
        IReadOnlyList<long> playerIds,
        long winnerId,
        IReadOnlyDictionary<long, int>? finalRanks = null,
        IReadOnlyDictionary<long, int>? teamByPlayerId = null,
        IReadOnlyDictionary<long, KillerBilan>? killerOutcomes = null)
    {
        var matchId = CreateMatch(
            gameType,
            startingScore: gameType.IsX01() ? 301 : 0,
            doubleOut: true,
            playerIds,
            teamByPlayerId);
        CompleteMatch(matchId, winnerId, finalScore: 0, finalRanks, killerOutcomes);
        return matchId;
    }

    /// <summary>Utilisé quand on annule le lancer gagnant : la partie repasse en cours.</summary>
    protected void ReopenMatch(long matchId) =>
        Execute(
            "UPDATE matches SET status = 'IN_PROGRESS', winnerPlayerId = NULL, endedAt = NULL WHERE id = $matchId",
            ("$matchId", matchId));

    /// <summary>Efface tout ce qui n'a de sens que sur une partie close, éliminations comprises.</summary>
    protected void ClearWinners(long matchId) =>
        Execute(
            """
            UPDATE match_players
            SET isWinner = 0, finalScore = 0, finalRank = 0,
                killerEliminations = 0, wasEliminated = 0
            WHERE matchId = $matchId
            """,
            ("$matchId", matchId));

    protected void DeleteMatch(long matchId) =>
        Execute("DELETE FROM matches WHERE id = $matchId", ("$matchId", matchId));

    /// <summary>Fixe la date de fin d'une partie, pour rendre l'ordre des parties certain.</summary>
    protected void EndAt(long matchId, long endedAt) =>
        Execute("UPDATE matches SET endedAt = $endedAt WHERE id = $matchId", ("$endedAt", endedAt), ("$matchId", matchId));

    protected IReadOnlyList<PlayerStatAggregate> Leaderboard() => Dao.GetLeaderboardStats();

    protected PlayerStatAggregate StatsOf(string name) => Leaderboard().First(it => it.Name == name);

    // ------------------------------------------------------------------- SQL

    protected void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var command = Command(sql, parameters);
        command.ExecuteNonQuery();
    }

    private long Insert(string sql, params (string Name, object Value)[] parameters)
    {
        using var command = Command(sql + "; SELECT last_insert_rowid();", parameters);
        return (long)command.ExecuteScalar()!;
    }

    private SqliteCommand Command(string sql, (string Name, object Value)[] parameters)
    {
        var command = Db.Connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }
}
