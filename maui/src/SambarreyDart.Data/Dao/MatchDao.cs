using Microsoft.Data.Sqlite;
using static SambarreyDart.Data.SqliteExtensions;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Dao;

/// <summary>Les parties, leur composition et leurs lancers.</summary>
public sealed class MatchDao
{
    private readonly SqliteConnection _connection;

    public MatchDao(SqliteConnection connection)
    {
        _connection = connection;
    }

    public MatchDao(DartDatabase database)
        : this(database.Connection)
    {
    }

    public long InsertMatch(MatchEntity match) =>
        _connection.Insert(
            "INSERT OR REPLACE INTO `matches` (`id`,`gameType`,`startingScore`,`doubleOut`,`status`,`winnerPlayerId`,`createdAt`,`endedAt`) "
            + "VALUES (nullif(:id, 0),:gameType,:startingScore,:doubleOut,:status,:winnerPlayerId,:createdAt,:endedAt)",
            P(":id", match.Id),
            P(":gameType", match.GameType.StorageName()),
            P(":startingScore", match.StartingScore),
            P(":doubleOut", match.DoubleOut ? 1 : 0),
            P(":status", match.Status.StorageName()),
            P(":winnerPlayerId", match.WinnerPlayerId),
            P(":createdAt", match.CreatedAt),
            P(":endedAt", match.EndedAt));

    public void InsertMatchPlayers(IReadOnlyList<MatchPlayerEntity> matchPlayers)
    {
        foreach (var matchPlayer in matchPlayers)
        {
            _connection.Execute(
                "INSERT OR REPLACE INTO `match_players` (`matchId`,`playerId`,`orderPosition`,`finalScore`,`isWinner`,"
                + "`killerTargetNumber`,`teamNumber`,`finalRank`,`killerEliminations`,`wasEliminated`) "
                + "VALUES (:matchId,:playerId,:orderPosition,:finalScore,:isWinner,"
                + ":killerTargetNumber,:teamNumber,:finalRank,:killerEliminations,:wasEliminated)",
                P(":matchId", matchPlayer.MatchId),
                P(":playerId", matchPlayer.PlayerId),
                P(":orderPosition", matchPlayer.OrderPosition),
                P(":finalScore", matchPlayer.FinalScore),
                P(":isWinner", matchPlayer.IsWinner ? 1 : 0),
                P(":killerTargetNumber", matchPlayer.KillerTargetNumber),
                P(":teamNumber", matchPlayer.TeamNumber),
                P(":finalRank", matchPlayer.FinalRank),
                P(":killerEliminations", matchPlayer.KillerEliminations),
                P(":wasEliminated", matchPlayer.WasEliminated ? 1 : 0));
        }
    }

    public long InsertThrow(ThrowEntity throwEntity) =>
        _connection.Insert(
            "INSERT OR REPLACE INTO `throws` (`id`,`matchId`,`playerId`,`legIndex`,`turnIndex`,`dartIndex`,`baseValue`,`multiplier`,`isBust`,`timestamp`) "
            + "VALUES (nullif(:id, 0),:matchId,:playerId,:legIndex,:turnIndex,:dartIndex,:baseValue,:multiplier,:isBust,:timestamp)",
            P(":id", throwEntity.Id),
            P(":matchId", throwEntity.MatchId),
            P(":playerId", throwEntity.PlayerId),
            P(":legIndex", throwEntity.LegIndex),
            P(":turnIndex", throwEntity.TurnIndex),
            P(":dartIndex", throwEntity.DartIndex),
            P(":baseValue", throwEntity.BaseValue),
            P(":multiplier", throwEntity.Multiplier),
            P(":isBust", throwEntity.IsBust ? 1 : 0),
            P(":timestamp", throwEntity.Timestamp));

    public IReadOnlyList<MatchEntity> GetAllMatches() =>
        _connection.Query("SELECT * FROM matches ORDER BY createdAt DESC", EntityMappers.Match);

    public IReadOnlyList<MatchEntity> GetInProgressMatches() =>
        _connection.Query(
            "SELECT * FROM matches WHERE status = 'IN_PROGRESS' ORDER BY createdAt DESC", EntityMappers.Match);

    public MatchEntity? GetMatchById(long matchId) =>
        _connection.QueryFirstOrDefault(
            "SELECT * FROM matches WHERE id = :matchId", EntityMappers.Match, P(":matchId", matchId));

    public IReadOnlyList<MatchPlayerEntity> GetMatchPlayers(long matchId) =>
        _connection.Query(
            "SELECT * FROM match_players WHERE matchId = :matchId ORDER BY orderPosition ASC",
            EntityMappers.MatchPlayer,
            P(":matchId", matchId));

    /// <summary>Composition de plusieurs parties d'un coup, pour éviter une requête par partie.</summary>
    public IReadOnlyList<MatchPlayerEntity> GetMatchPlayersFor(IReadOnlyList<long> matchIds)
    {
        var parameters = new List<SqlParameter>(matchIds.Count);
        var placeholders = SqliteExtensions.ExpandList(":matchIds", matchIds, parameters);
        return _connection.Query(
            $"SELECT * FROM match_players WHERE matchId IN ({placeholders}) ORDER BY orderPosition ASC",
            EntityMappers.MatchPlayer,
            parameters.ToArray());
    }

    public IReadOnlyList<ThrowEntity> GetMatchThrows(long matchId) =>
        _connection.Query(
            "SELECT * FROM throws WHERE matchId = :matchId ORDER BY id ASC", EntityMappers.Throw, P(":matchId", matchId));

    public void SetKillerTargetNumber(long matchId, long playerId, int targetNumber) =>
        _connection.Execute(
            "UPDATE match_players SET killerTargetNumber = :targetNumber WHERE matchId = :matchId AND playerId = :playerId",
            P(":targetNumber", targetNumber),
            P(":matchId", matchId),
            P(":playerId", playerId));

    public void DeleteLastThrow(long matchId) =>
        _connection.Execute(
            "DELETE FROM throws WHERE id = (SELECT id FROM throws WHERE matchId = :matchId ORDER BY id DESC LIMIT 1)",
            P(":matchId", matchId));

    public void DeleteMatch(long matchId) =>
        _connection.Execute("DELETE FROM matches WHERE id = :matchId", P(":matchId", matchId));

    public void CompleteMatch(long matchId, long winnerId, long? endedAt = null) =>
        _connection.Execute(
            "UPDATE matches SET status = 'COMPLETED', winnerPlayerId = :winnerId, endedAt = :endedAt WHERE id = :matchId",
            P(":winnerId", winnerId),
            P(":endedAt", endedAt ?? Timestamps.Now()),
            P(":matchId", matchId));

    public void MarkPlayerAsWinner(long matchId, long winnerId, int finalScore) =>
        _connection.Execute(
            "UPDATE match_players SET isWinner = 1, finalScore = :finalScore WHERE matchId = :matchId AND playerId = :winnerId",
            P(":finalScore", finalScore),
            P(":matchId", matchId),
            P(":winnerId", winnerId));

    /// <summary>Utilisé quand on annule le lancer gagnant : la partie repasse en cours.</summary>
    public void ReopenMatch(long matchId) =>
        _connection.Execute(
            "UPDATE matches SET status = 'IN_PROGRESS', winnerPlayerId = NULL, endedAt = NULL WHERE id = :matchId",
            P(":matchId", matchId));

    /// <summary>
    /// Efface tout ce qui n'a de sens que sur une partie close.
    ///
    /// Les éliminations en font partie : la partie rouverte, le rejeu les recalculera, et les laisser
    /// figées ferait doubler le compteur du joueur la prochaine fois qu'on clôture.
    /// </summary>
    public void ClearWinners(long matchId) =>
        _connection.Execute(
            """
            UPDATE match_players
            SET isWinner = 0, finalScore = 0, finalRank = 0,
                killerEliminations = 0, wasEliminated = 0
            WHERE matchId = :matchId
            """,
            P(":matchId", matchId));

    public void SetFinalRank(long matchId, long playerId, int rank) =>
        _connection.Execute(
            "UPDATE match_players SET finalRank = :rank WHERE matchId = :matchId AND playerId = :playerId",
            P(":rank", rank),
            P(":matchId", matchId),
            P(":playerId", playerId));

    public void SetKillerOutcome(long matchId, long playerId, int eliminations, bool wasEliminated) =>
        _connection.Execute(
            """
            UPDATE match_players
            SET killerEliminations = :eliminations, wasEliminated = :wasEliminated
            WHERE matchId = :matchId AND playerId = :playerId
            """,
            P(":eliminations", eliminations),
            P(":wasEliminated", wasEliminated ? 1 : 0),
            P(":matchId", matchId),
            P(":playerId", playerId));
}
