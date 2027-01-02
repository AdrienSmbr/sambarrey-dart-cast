using Microsoft.Data.Sqlite;
using static SambarreyDart.Data.SqliteExtensions;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Dao;

/// <summary>Une place de joueur dans une partie retenue par l'épreuve fléchettes.</summary>
public sealed record DartsPlacementRow(long MatchId, long PlayerId, int Rank);

/// <summary>
/// Tout ce qui touche aux olympiades.
///
/// Les lectures se font par olympiade entière (une requête par table, jamais une par équipe) : l'écran
/// de détail affiche de toute façon tout en même temps, et un classement se recalcule à chaque
/// changement.
/// </summary>
public sealed class OlympiadDao
{
    private readonly SqliteConnection _connection;

    public OlympiadDao(SqliteConnection connection)
    {
        _connection = connection;
    }

    public OlympiadDao(DartDatabase database)
        : this(database.Connection)
    {
    }

    // ------------------------------------------------------------ OLYMPIADES

    public long InsertOlympiad(OlympiadEntity olympiad) =>
        _connection.Insert(
            "INSERT OR ABORT INTO `olympiads` (`id`,`name`,`createdAt`,`eventDate`) VALUES (nullif(:id, 0),:name,:createdAt,:eventDate)",
            P(":id", olympiad.Id),
            P(":name", olympiad.Name),
            P(":createdAt", olympiad.CreatedAt),
            P(":eventDate", olympiad.EventDate));

    public IReadOnlyList<OlympiadEntity> ObserveOlympiads() =>
        _connection.Query("SELECT * FROM olympiads ORDER BY createdAt DESC", EntityMappers.Olympiad);

    public OlympiadEntity? ObserveOlympiad(long olympiadId) =>
        _connection.QueryFirstOrDefault(
            "SELECT * FROM olympiads WHERE id = :olympiadId", EntityMappers.Olympiad, P(":olympiadId", olympiadId));

    public void UpdateOlympiad(long olympiadId, string name, long eventDate) =>
        _connection.Execute(
            "UPDATE olympiads SET name = :name, eventDate = :eventDate WHERE id = :olympiadId",
            P(":name", name),
            P(":eventDate", eventDate),
            P(":olympiadId", olympiadId));

    public void DeleteOlympiad(long olympiadId) =>
        _connection.Execute("DELETE FROM olympiads WHERE id = :olympiadId", P(":olympiadId", olympiadId));

    // --------------------------------------------------------------- ÉQUIPES

    public long InsertTeam(OlympiadTeamEntity team) =>
        _connection.Insert(
            "INSERT OR ABORT INTO `olympiad_teams` (`id`,`olympiadId`,`name`,`colorHex`,`orderPosition`) "
            + "VALUES (nullif(:id, 0),:olympiadId,:name,:colorHex,:orderPosition)",
            P(":id", team.Id),
            P(":olympiadId", team.OlympiadId),
            P(":name", team.Name),
            P(":colorHex", team.ColorHex),
            P(":orderPosition", team.OrderPosition));

    public void UpdateTeam(long teamId, string name, string colorHex) =>
        _connection.Execute(
            "UPDATE olympiad_teams SET name = :name, colorHex = :colorHex WHERE id = :teamId",
            P(":name", name),
            P(":colorHex", colorHex),
            P(":teamId", teamId));

    public void DeleteTeam(long teamId) =>
        _connection.Execute("DELETE FROM olympiad_teams WHERE id = :teamId", P(":teamId", teamId));

    public IReadOnlyList<OlympiadTeamEntity> ObserveTeams(long olympiadId) =>
        _connection.Query(
            "SELECT * FROM olympiad_teams WHERE olympiadId = :olympiadId ORDER BY orderPosition ASC, id ASC",
            EntityMappers.OlympiadTeam,
            P(":olympiadId", olympiadId));

    public int LastTeamPosition(long olympiadId) =>
        (int)_connection.ScalarLong(
            "SELECT COALESCE(MAX(orderPosition), 0) FROM olympiad_teams WHERE olympiadId = :olympiadId",
            P(":olympiadId", olympiadId));

    // ------------------------------------------------------------- COMPOSITION

    public void InsertMembers(IReadOnlyList<OlympiadTeamMemberEntity> members)
    {
        foreach (var member in members)
        {
            _connection.Execute(
                "INSERT OR REPLACE INTO `olympiad_team_members` (`teamId`,`playerId`) VALUES (:teamId,:playerId)",
                P(":teamId", member.TeamId),
                P(":playerId", member.PlayerId));
        }
    }

    public void ClearMembers(long teamId) =>
        _connection.Execute("DELETE FROM olympiad_team_members WHERE teamId = :teamId", P(":teamId", teamId));

    public IReadOnlyList<OlympiadTeamMemberEntity> ObserveMembers(long olympiadId) =>
        _connection.Query(
            """
            SELECT m.* FROM olympiad_team_members m
            INNER JOIN olympiad_teams t ON t.id = m.teamId
            WHERE t.olympiadId = :olympiadId
            """,
            EntityMappers.OlympiadTeamMember,
            P(":olympiadId", olympiadId));

    // ---------------------------------------------------------------- SCORES

    public void UpsertScore(OlympiadScoreEntity score) =>
        _connection.Execute(
            "INSERT OR REPLACE INTO `olympiad_scores` (`teamId`,`sport`,`value`) VALUES (:teamId,:sport,:value)",
            P(":teamId", score.TeamId),
            P(":sport", score.Sport.StorageName()),
            P(":value", score.Value));

    public void DeleteScore(long teamId, OlympiadSport sport) =>
        _connection.Execute(
            "DELETE FROM olympiad_scores WHERE teamId = :teamId AND sport = :sport",
            P(":teamId", teamId),
            P(":sport", sport.StorageName()));

    public IReadOnlyList<OlympiadScoreEntity> ObserveScores(long olympiadId) =>
        _connection.Query(
            """
            SELECT s.* FROM olympiad_scores s
            INNER JOIN olympiad_teams t ON t.id = s.teamId
            WHERE t.olympiadId = :olympiadId
            """,
            EntityMappers.OlympiadScore,
            P(":olympiadId", olympiadId));

    // ------------------------------------------------------------ RENCONTRES

    public long InsertMatch(OlympiadMatchEntity match) =>
        _connection.Insert(
            "INSERT OR ABORT INTO `olympiad_matches` (`id`,`olympiadId`,`sport`,`teamAId`,`teamBId`,`playedAt`) "
            + "VALUES (nullif(:id, 0),:olympiadId,:sport,:teamAId,:teamBId,:playedAt)",
            P(":id", match.Id),
            P(":olympiadId", match.OlympiadId),
            P(":sport", match.Sport.StorageName()),
            P(":teamAId", match.TeamAId),
            P(":teamBId", match.TeamBId),
            P(":playedAt", match.PlayedAt));

    public void DeleteMatch(long matchId) =>
        _connection.Execute("DELETE FROM olympiad_matches WHERE id = :matchId", P(":matchId", matchId));

    public IReadOnlyList<OlympiadMatchEntity> ObserveMatches(long olympiadId) =>
        _connection.Query(
            "SELECT * FROM olympiad_matches WHERE olympiadId = :olympiadId ORDER BY playedAt ASC",
            EntityMappers.OlympiadMatch,
            P(":olympiadId", olympiadId));

    public void InsertSets(IReadOnlyList<OlympiadMatchSetEntity> sets)
    {
        foreach (var set in sets)
        {
            _connection.Execute(
                "INSERT OR REPLACE INTO `olympiad_match_sets` (`matchId`,`setIndex`,`scoreA`,`scoreB`) "
                + "VALUES (:matchId,:setIndex,:scoreA,:scoreB)",
                P(":matchId", set.MatchId),
                P(":setIndex", set.SetIndex),
                P(":scoreA", set.ScoreA),
                P(":scoreB", set.ScoreB));
        }
    }

    public void ClearSets(long matchId) =>
        _connection.Execute("DELETE FROM olympiad_match_sets WHERE matchId = :matchId", P(":matchId", matchId));

    public IReadOnlyList<OlympiadMatchSetEntity> ObserveMatchSets(long olympiadId) =>
        _connection.Query(
            """
            SELECT s.* FROM olympiad_match_sets s
            INNER JOIN olympiad_matches m ON m.id = s.matchId
            WHERE m.olympiadId = :olympiadId
            ORDER BY s.setIndex ASC
            """,
            EntityMappers.OlympiadMatchSet,
            P(":olympiadId", olympiadId));

    public void InsertMatchPlayers(IReadOnlyList<OlympiadMatchPlayerEntity> players)
    {
        foreach (var player in players)
        {
            _connection.Execute(
                "INSERT OR REPLACE INTO `olympiad_match_players` (`matchId`,`playerId`,`isTeamA`) "
                + "VALUES (:matchId,:playerId,:isTeamA)",
                P(":matchId", player.MatchId),
                P(":playerId", player.PlayerId),
                P(":isTeamA", player.IsTeamA ? 1 : 0));
        }
    }

    public void ClearMatchPlayers(long matchId) =>
        _connection.Execute("DELETE FROM olympiad_match_players WHERE matchId = :matchId", P(":matchId", matchId));

    public IReadOnlyList<OlympiadMatchPlayerEntity> ObserveMatchPlayers(long olympiadId) =>
        _connection.Query(
            """
            SELECT p.* FROM olympiad_match_players p
            INNER JOIN olympiad_matches m ON m.id = p.matchId
            WHERE m.olympiadId = :olympiadId
            """,
            EntityMappers.OlympiadMatchPlayer,
            P(":olympiadId", olympiadId));

    // ------------------------------------------------------------ FLÉCHETTES

    public void LinkDartsMatch(OlympiadDartsMatchEntity link) =>
        _connection.Execute(
            "INSERT OR REPLACE INTO `olympiad_darts_matches` (`olympiadId`,`matchId`) VALUES (:olympiadId,:matchId)",
            P(":olympiadId", link.OlympiadId),
            P(":matchId", link.MatchId));

    public void UnlinkDartsMatch(long olympiadId, long matchId) =>
        _connection.Execute(
            "DELETE FROM olympiad_darts_matches WHERE olympiadId = :olympiadId AND matchId = :matchId",
            P(":olympiadId", olympiadId),
            P(":matchId", matchId));

    public IReadOnlyList<OlympiadDartsMatchEntity> ObserveDartsMatches(long olympiadId) =>
        _connection.Query(
            "SELECT * FROM olympiad_darts_matches WHERE olympiadId = :olympiadId",
            EntityMappers.OlympiadDartsMatch,
            P(":olympiadId", olympiadId));

    /// <summary>
    /// Places de chaque joueur dans les parties retenues.
    ///
    /// <c>finalRank</c> vaut 0 sur les parties d'avant la v5 de la base : le repli sur <c>isWinner</c>
    /// évite qu'une vieille partie retenue dans une olympiade ne rapporte rien à personne alors qu'elle
    /// a bien eu un vainqueur.
    /// </summary>
    public IReadOnlyList<DartsPlacementRow> ObserveDartsPlacements(long olympiadId) =>
        _connection.Query(
            """
            SELECT mp.matchId AS matchId,
                   mp.playerId AS playerId,
                   CASE WHEN mp.finalRank > 0 THEN mp.finalRank
                        WHEN mp.isWinner = 1 THEN 1
                        ELSE 0 END AS rank
            FROM match_players mp
            INNER JOIN olympiad_darts_matches link ON link.matchId = mp.matchId
            WHERE link.olympiadId = :olympiadId
            """,
            EntityMappers.DartsPlacement,
            P(":olympiadId", olympiadId));
}
