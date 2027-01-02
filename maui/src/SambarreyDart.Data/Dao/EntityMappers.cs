using Microsoft.Data.Sqlite;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Dao;

/// <summary>
/// Les mappeurs ligne vers entité, écrits à la main.
///
/// Chacun repère ses colonnes par leur nom une fois par requête, puis lit chaque ligne par position :
/// l'ordre des colonnes d'un <c>SELECT *</c> n'a donc pas à être celui qu'on croit (une base migrée
/// et une base créée à neuf ne le garantissent pas).
/// </summary>
internal static class EntityMappers
{
    public static Func<SqliteDataReader, PlayerEntity> Player(SqliteDataReader reader)
    {
        var id = reader.GetOrdinal("id");
        var name = reader.GetOrdinal("name");
        var avatarColorHex = reader.GetOrdinal("avatarColorHex");
        var createdAt = reader.GetOrdinal("createdAt");
        var turnAnnouncement = reader.GetOrdinal("turnAnnouncement");
        return r => new PlayerEntity
        {
            Id = r.GetInt64(id),
            Name = r.GetString(name),
            AvatarColorHex = r.GetString(avatarColorHex),
            CreatedAt = r.GetInt64(createdAt),
            TurnAnnouncement = r.GetNullableString(turnAnnouncement),
        };
    }

    public static Func<SqliteDataReader, MatchEntity> Match(SqliteDataReader reader)
    {
        var id = reader.GetOrdinal("id");
        var gameType = reader.GetOrdinal("gameType");
        var startingScore = reader.GetOrdinal("startingScore");
        var doubleOut = reader.GetOrdinal("doubleOut");
        var status = reader.GetOrdinal("status");
        var winnerPlayerId = reader.GetOrdinal("winnerPlayerId");
        var createdAt = reader.GetOrdinal("createdAt");
        var endedAt = reader.GetOrdinal("endedAt");
        return r => new MatchEntity
        {
            Id = r.GetInt64(id),
            GameType = GameTypeExtensions.ParseGameType(r.GetString(gameType)),
            StartingScore = r.GetInt32(startingScore),
            DoubleOut = r.GetBool(doubleOut),
            Status = GameTypeExtensions.ParseMatchStatus(r.GetString(status)),
            WinnerPlayerId = r.GetNullableLong(winnerPlayerId),
            CreatedAt = r.GetInt64(createdAt),
            EndedAt = r.GetNullableLong(endedAt),
        };
    }

    public static Func<SqliteDataReader, MatchPlayerEntity> MatchPlayer(SqliteDataReader reader)
    {
        var matchId = reader.GetOrdinal("matchId");
        var playerId = reader.GetOrdinal("playerId");
        var orderPosition = reader.GetOrdinal("orderPosition");
        var finalScore = reader.GetOrdinal("finalScore");
        var isWinner = reader.GetOrdinal("isWinner");
        var killerTargetNumber = reader.GetOrdinal("killerTargetNumber");
        var teamNumber = reader.GetOrdinal("teamNumber");
        var finalRank = reader.GetOrdinal("finalRank");
        var killerEliminations = reader.GetOrdinal("killerEliminations");
        var wasEliminated = reader.GetOrdinal("wasEliminated");
        return r => new MatchPlayerEntity
        {
            MatchId = r.GetInt64(matchId),
            PlayerId = r.GetInt64(playerId),
            OrderPosition = r.GetInt32(orderPosition),
            FinalScore = r.GetInt32(finalScore),
            IsWinner = r.GetBool(isWinner),
            KillerTargetNumber = r.GetInt32(killerTargetNumber),
            TeamNumber = r.GetInt32(teamNumber),
            FinalRank = r.GetInt32(finalRank),
            KillerEliminations = r.GetInt32(killerEliminations),
            WasEliminated = r.GetBool(wasEliminated),
        };
    }

    public static Func<SqliteDataReader, ThrowEntity> Throw(SqliteDataReader reader)
    {
        var id = reader.GetOrdinal("id");
        var matchId = reader.GetOrdinal("matchId");
        var playerId = reader.GetOrdinal("playerId");
        var legIndex = reader.GetOrdinal("legIndex");
        var turnIndex = reader.GetOrdinal("turnIndex");
        var dartIndex = reader.GetOrdinal("dartIndex");
        var baseValue = reader.GetOrdinal("baseValue");
        var multiplier = reader.GetOrdinal("multiplier");
        var isBust = reader.GetOrdinal("isBust");
        var timestamp = reader.GetOrdinal("timestamp");
        return r => new ThrowEntity
        {
            Id = r.GetInt64(id),
            MatchId = r.GetInt64(matchId),
            PlayerId = r.GetInt64(playerId),
            LegIndex = r.GetInt32(legIndex),
            TurnIndex = r.GetInt32(turnIndex),
            DartIndex = r.GetInt32(dartIndex),
            BaseValue = r.GetInt32(baseValue),
            Multiplier = r.GetInt32(multiplier),
            IsBust = r.GetBool(isBust),
            Timestamp = r.GetInt64(timestamp),
        };
    }

    public static Func<SqliteDataReader, OlympiadEntity> Olympiad(SqliteDataReader reader)
    {
        var id = reader.GetOrdinal("id");
        var name = reader.GetOrdinal("name");
        var createdAt = reader.GetOrdinal("createdAt");
        var eventDate = reader.GetOrdinal("eventDate");
        return r => new OlympiadEntity
        {
            Id = r.GetInt64(id),
            Name = r.GetString(name),
            CreatedAt = r.GetInt64(createdAt),
            EventDate = r.GetInt64(eventDate),
        };
    }

    public static Func<SqliteDataReader, OlympiadTeamEntity> OlympiadTeam(SqliteDataReader reader)
    {
        var id = reader.GetOrdinal("id");
        var olympiadId = reader.GetOrdinal("olympiadId");
        var name = reader.GetOrdinal("name");
        var colorHex = reader.GetOrdinal("colorHex");
        var orderPosition = reader.GetOrdinal("orderPosition");
        return r => new OlympiadTeamEntity
        {
            Id = r.GetInt64(id),
            OlympiadId = r.GetInt64(olympiadId),
            Name = r.GetString(name),
            ColorHex = r.GetString(colorHex),
            OrderPosition = r.GetInt32(orderPosition),
        };
    }

    public static Func<SqliteDataReader, OlympiadTeamMemberEntity> OlympiadTeamMember(SqliteDataReader reader)
    {
        var teamId = reader.GetOrdinal("teamId");
        var playerId = reader.GetOrdinal("playerId");
        return r => new OlympiadTeamMemberEntity { TeamId = r.GetInt64(teamId), PlayerId = r.GetInt64(playerId) };
    }

    public static Func<SqliteDataReader, OlympiadScoreEntity> OlympiadScore(SqliteDataReader reader)
    {
        var teamId = reader.GetOrdinal("teamId");
        var sport = reader.GetOrdinal("sport");
        var value = reader.GetOrdinal("value");
        return r => new OlympiadScoreEntity
        {
            TeamId = r.GetInt64(teamId),
            Sport = OlympiadSportExtensions.ParseOlympiadSport(r.GetString(sport)),
            Value = r.GetDouble(value),
        };
    }

    public static Func<SqliteDataReader, OlympiadMatchEntity> OlympiadMatch(SqliteDataReader reader)
    {
        var id = reader.GetOrdinal("id");
        var olympiadId = reader.GetOrdinal("olympiadId");
        var sport = reader.GetOrdinal("sport");
        var teamAId = reader.GetOrdinal("teamAId");
        var teamBId = reader.GetOrdinal("teamBId");
        var playedAt = reader.GetOrdinal("playedAt");
        return r => new OlympiadMatchEntity
        {
            Id = r.GetInt64(id),
            OlympiadId = r.GetInt64(olympiadId),
            Sport = OlympiadSportExtensions.ParseOlympiadSport(r.GetString(sport)),
            TeamAId = r.GetInt64(teamAId),
            TeamBId = r.GetInt64(teamBId),
            PlayedAt = r.GetInt64(playedAt),
        };
    }

    public static Func<SqliteDataReader, OlympiadMatchSetEntity> OlympiadMatchSet(SqliteDataReader reader)
    {
        var matchId = reader.GetOrdinal("matchId");
        var setIndex = reader.GetOrdinal("setIndex");
        var scoreA = reader.GetOrdinal("scoreA");
        var scoreB = reader.GetOrdinal("scoreB");
        return r => new OlympiadMatchSetEntity
        {
            MatchId = r.GetInt64(matchId),
            SetIndex = r.GetInt32(setIndex),
            ScoreA = r.GetInt32(scoreA),
            ScoreB = r.GetInt32(scoreB),
        };
    }

    public static Func<SqliteDataReader, OlympiadMatchPlayerEntity> OlympiadMatchPlayer(SqliteDataReader reader)
    {
        var matchId = reader.GetOrdinal("matchId");
        var playerId = reader.GetOrdinal("playerId");
        var isTeamA = reader.GetOrdinal("isTeamA");
        return r => new OlympiadMatchPlayerEntity
        {
            MatchId = r.GetInt64(matchId),
            PlayerId = r.GetInt64(playerId),
            IsTeamA = r.GetBool(isTeamA),
        };
    }

    public static Func<SqliteDataReader, OlympiadDartsMatchEntity> OlympiadDartsMatch(SqliteDataReader reader)
    {
        var olympiadId = reader.GetOrdinal("olympiadId");
        var matchId = reader.GetOrdinal("matchId");
        return r => new OlympiadDartsMatchEntity { OlympiadId = r.GetInt64(olympiadId), MatchId = r.GetInt64(matchId) };
    }

    public static Func<SqliteDataReader, DartsPlacementRow> DartsPlacement(SqliteDataReader reader)
    {
        var matchId = reader.GetOrdinal("matchId");
        var playerId = reader.GetOrdinal("playerId");
        var rank = reader.GetOrdinal("rank");
        return r => new DartsPlacementRow(r.GetInt64(matchId), r.GetInt64(playerId), r.GetInt32(rank));
    }

    public static Func<SqliteDataReader, TrainingSessionEntity> TrainingSession(SqliteDataReader reader)
    {
        var id = reader.GetOrdinal("id");
        var playerId = reader.GetOrdinal("playerId");
        var kind = reader.GetOrdinal("kind");
        var startedAt = reader.GetOrdinal("startedAt");
        var endedAt = reader.GetOrdinal("endedAt");
        var score = reader.GetOrdinal("score");
        var dartsThrown = reader.GetOrdinal("dartsThrown");
        var pointsScored = reader.GetOrdinal("pointsScored");
        var hits = reader.GetOrdinal("hits");
        var attempts = reader.GetOrdinal("attempts");
        return r => new TrainingSessionEntity
        {
            Id = r.GetInt64(id),
            PlayerId = r.GetInt64(playerId),
            Kind = TrainingKindExtensions.ParseTrainingKind(r.GetString(kind)),
            StartedAt = r.GetInt64(startedAt),
            EndedAt = r.GetNullableLong(endedAt),
            Score = r.GetInt32(score),
            DartsThrown = r.GetInt32(dartsThrown),
            PointsScored = r.GetInt32(pointsScored),
            Hits = r.GetInt32(hits),
            Attempts = r.GetInt32(attempts),
        };
    }
}
