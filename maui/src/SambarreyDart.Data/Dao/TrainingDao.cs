using Microsoft.Data.Sqlite;
using static SambarreyDart.Data.SqliteExtensions;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Dao;

/// <summary>
/// Les séances d'entraînement d'un joueur.
///
/// Seules les séances terminées (<c>endedAt</c> non nul) entrent dans les records et la progression :
/// une séance abandonnée après deux fléchettes donnerait un faux record de « meilleure moyenne » sur
/// un échantillon qui ne veut rien dire.
/// </summary>
public sealed class TrainingDao
{
    private readonly SqliteConnection _connection;

    public TrainingDao(SqliteConnection connection)
    {
        _connection = connection;
    }

    public TrainingDao(DartDatabase database)
        : this(database.Connection)
    {
    }

    public long InsertSession(TrainingSessionEntity session) =>
        _connection.Insert(
            "INSERT OR ABORT INTO `training_sessions` (`id`,`playerId`,`kind`,`startedAt`,`endedAt`,`score`,`dartsThrown`,`pointsScored`,`hits`,`attempts`) "
            + "VALUES (nullif(:id, 0),:playerId,:kind,:startedAt,:endedAt,:score,:dartsThrown,:pointsScored,:hits,:attempts)",
            P(":id", session.Id),
            P(":playerId", session.PlayerId),
            P(":kind", session.Kind.StorageName()),
            P(":startedAt", session.StartedAt),
            P(":endedAt", session.EndedAt),
            P(":score", session.Score),
            P(":dartsThrown", session.DartsThrown),
            P(":pointsScored", session.PointsScored),
            P(":hits", session.Hits),
            P(":attempts", session.Attempts));

    public void FinishSession(
        long sessionId, long endedAt, int score, int dartsThrown, int pointsScored, int hits, int attempts) =>
        _connection.Execute(
            """
            UPDATE training_sessions
            SET endedAt = :endedAt, score = :score, dartsThrown = :dartsThrown,
                pointsScored = :pointsScored, hits = :hits, attempts = :attempts
            WHERE id = :sessionId
            """,
            P(":endedAt", endedAt),
            P(":score", score),
            P(":dartsThrown", dartsThrown),
            P(":pointsScored", pointsScored),
            P(":hits", hits),
            P(":attempts", attempts),
            P(":sessionId", sessionId));

    public void DeleteSession(long sessionId) =>
        _connection.Execute("DELETE FROM training_sessions WHERE id = :sessionId", P(":sessionId", sessionId));

    /// <summary>Les séances abandonnées : rien à en tirer, elles encombrent l'historique.</summary>
    public void DeleteUnfinishedSessions(long playerId) =>
        _connection.Execute(
            "DELETE FROM training_sessions WHERE playerId = :playerId AND endedAt IS NULL", P(":playerId", playerId));

    public IReadOnlyList<TrainingSessionEntity> ObserveRecentSessions(long playerId, int limit = 50) =>
        _connection.Query(
            """
            SELECT * FROM training_sessions
            WHERE playerId = :playerId AND endedAt IS NOT NULL
            ORDER BY endedAt DESC
            LIMIT :limit
            """,
            EntityMappers.TrainingSession,
            P(":playerId", playerId),
            P(":limit", limit));

    /// <summary>
    /// Le dernier test de niveau passé : c'est lui qui donne le palier affiché.
    ///
    /// Le dernier et non le meilleur : un palier doit refléter le niveau actuel, pas le meilleur jour
    /// de l'année.
    /// </summary>
    public TrainingSessionEntity? ObserveLatestSkillTest(long playerId) =>
        _connection.QueryFirstOrDefault(
            """
            SELECT * FROM training_sessions
            WHERE playerId = :playerId AND kind = 'SKILL_TEST' AND endedAt IS NOT NULL
            ORDER BY endedAt DESC LIMIT 1
            """,
            EntityMappers.TrainingSession,
            P(":playerId", playerId));

    /// <summary>Meilleure moyenne réalisée sur un exercice, tous jours confondus.</summary>
    public double? ObserveBestAverage(long playerId, TrainingKind kind)
    {
        var value = _connection.Scalar(
            """
            SELECT MAX(pointsScored * 3.0 / dartsThrown) FROM training_sessions
            WHERE playerId = :playerId AND kind = :kind
              AND endedAt IS NOT NULL AND dartsThrown > 0
            """,
            P(":playerId", playerId),
            P(":kind", kind.StorageName()));
        return value is null ? null : Convert.ToDouble(value);
    }

    /// <summary>Meilleur score sur un exercice qui se note en points (Bob's 27).</summary>
    public int? ObserveBestScore(long playerId, TrainingKind kind)
    {
        var value = _connection.Scalar(
            """
            SELECT MAX(score) FROM training_sessions
            WHERE playerId = :playerId AND kind = :kind AND endedAt IS NOT NULL
            """,
            P(":playerId", playerId),
            P(":kind", kind.StorageName()));
        return value is null ? null : Convert.ToInt32(value);
    }

    /// <summary>Meilleur score sur un exercice où l'on cherche à descendre (Autour de l'horloge).</summary>
    public int? ObserveLowestScore(long playerId, TrainingKind kind)
    {
        var value = _connection.Scalar(
            """
            SELECT MIN(score) FROM training_sessions
            WHERE playerId = :playerId AND kind = :kind AND endedAt IS NOT NULL AND score > 0
            """,
            P(":playerId", playerId),
            P(":kind", kind.StorageName()));
        return value is null ? null : Convert.ToInt32(value);
    }

    public int ObserveSessionCount(long playerId) =>
        (int)_connection.ScalarLong(
            """
            SELECT COUNT(*) FROM training_sessions
            WHERE playerId = :playerId AND endedAt IS NOT NULL
            """,
            P(":playerId", playerId));
}
