namespace SambarreyDart.Domain.Entities;

/// <summary>
/// Les cinq épreuves de l'olympiade, chacune avec sa façon de compter :
/// par matchs (ping-pong, volley, baby-foot), par score unique (pétanque), ou calculé (fléchettes).
/// L'ordre de déclaration est l'ordre d'affichage.
/// </summary>
public enum OlympiadSport
{
    PingPong,
    Darts,
    Volley,
    BabyFoot,
    Petanque,
}

public static class OlympiadSportExtensions
{
    /// <summary>Les épreuves dans l'ordre d'affichage.</summary>
    public static IReadOnlyList<OlympiadSport> All { get; } =
        [OlympiadSport.PingPong, OlympiadSport.Darts, OlympiadSport.Volley, OlympiadSport.BabyFoot, OlympiadSport.Petanque];

    public static string Label(this OlympiadSport sport) => sport switch
    {
        OlympiadSport.PingPong => "Ping-pong",
        OlympiadSport.Darts => "Fléchettes",
        OlympiadSport.Volley => "Volley",
        OlympiadSport.BabyFoot => "Baby-foot",
        OlympiadSport.Petanque => "Pétanque",
        _ => throw new ArgumentOutOfRangeException(nameof(sport), sport, null),
    };

    /// <summary>Nombre de manches d'une rencontre. 0 : ce sport ne se joue pas en matchs.</summary>
    public static int MaxSets(this OlympiadSport sport) => sport switch
    {
        OlympiadSport.PingPong => 3,
        OlympiadSport.Volley => 3,
        OlympiadSport.BabyFoot => 2,
        _ => 0,
    };

    /// <summary>Format imposé par la maison (2 contre 2), ou null quand l'effectif est libre.</summary>
    public static int? PlayersPerSide(this OlympiadSport sport) => sport switch
    {
        OlympiadSport.PingPong => 2,
        OlympiadSport.BabyFoot => 2,
        _ => null,
    };

    /// <summary>Vrai quand le score ne se saisit pas mais se déduit de parties déjà jouées (fléchettes).</summary>
    public static bool IsComputed(this OlympiadSport sport) => sport == OlympiadSport.Darts;

    /// <summary>Vrai quand l'épreuve se joue en rencontres entre deux équipes.</summary>
    public static bool PlaysMatches(this OlympiadSport sport) => sport.MaxSets() > 0;

    /// <summary>Manches à gagner pour remporter la rencontre (deux dans les deux cas ; 1-1 reste un nul).</summary>
    public static int SetsToWin(this OlympiadSport sport) => sport.MaxSets() / 2 + 1;

    public static string FormatLabel(this OlympiadSport sport) =>
        sport.IsComputed() ? "Calculé depuis les parties de l'app"
        : sport.MaxSets() == 3 ? "Au meilleur des 3 manches"
        : sport.MaxSets() == 2 ? "2 manches (1-1 possible)"
        : "Un score par équipe";

    /// <summary>Nom persisté en base et clé du protocole Cast, identique à l'app Android.</summary>
    public static string StorageName(this OlympiadSport sport) => sport switch
    {
        OlympiadSport.PingPong => "PING_PONG",
        OlympiadSport.Darts => "DARTS",
        OlympiadSport.Volley => "VOLLEY",
        OlympiadSport.BabyFoot => "BABY_FOOT",
        OlympiadSport.Petanque => "PETANQUE",
        _ => throw new ArgumentOutOfRangeException(nameof(sport), sport, null),
    };

    public static OlympiadSport ParseOlympiadSport(string storageName) => storageName switch
    {
        "PING_PONG" => OlympiadSport.PingPong,
        "DARTS" => OlympiadSport.Darts,
        "VOLLEY" => OlympiadSport.Volley,
        "BABY_FOOT" => OlympiadSport.BabyFoot,
        "PETANQUE" => OlympiadSport.Petanque,
        _ => throw new ArgumentException($"Épreuve inconnue : {storageName}", nameof(storageName)),
    };
}

/// <summary>Table <c>olympiads</c>.</summary>
public sealed record OlympiadEntity
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public long CreatedAt { get; init; } = Timestamps.Now();

    /// <summary>Jour de l'olympiade, distinct de <see cref="CreatedAt"/> (on prépare parfois la veille).
    /// À la création, vaut <see cref="CreatedAt"/> si non renseigné.</summary>
    public long EventDate { get; init; }
}

/// <summary>Table <c>olympiad_teams</c>.</summary>
public sealed record OlympiadTeamEntity
{
    public long Id { get; init; }
    public long OlympiadId { get; init; }
    public string Name { get; init; } = "";
    public string ColorHex { get; init; } = "";
    public int OrderPosition { get; init; }
}

/// <summary>Table <c>olympiad_team_members</c> (clé : teamId + playerId).</summary>
public sealed record OlympiadTeamMemberEntity
{
    public long TeamId { get; init; }
    public long PlayerId { get; init; }
}

/// <summary>Table <c>olympiad_scores</c> (clé : teamId + sport) : le score saisi d'une équipe dans une épreuve.
/// Les points d'olympiade ne sont jamais stockés, ils se recalculent.</summary>
public sealed record OlympiadScoreEntity
{
    public long TeamId { get; init; }
    public OlympiadSport Sport { get; init; }
    public double Value { get; init; }
}

/// <summary>Table <c>olympiad_matches</c> : une rencontre entre deux équipes.</summary>
public sealed record OlympiadMatchEntity
{
    public long Id { get; init; }
    public long OlympiadId { get; init; }
    public OlympiadSport Sport { get; init; }
    public long TeamAId { get; init; }
    public long TeamBId { get; init; }
    public long PlayedAt { get; init; } = Timestamps.Now();
}

/// <summary>Table <c>olympiad_match_sets</c> (clé : matchId + setIndex). Une manche à 0-0 est une manche non jouée.</summary>
public sealed record OlympiadMatchSetEntity
{
    public long MatchId { get; init; }
    public int SetIndex { get; init; }
    public int ScoreA { get; init; }
    public int ScoreB { get; init; }
}

/// <summary>Table <c>olympiad_match_players</c> (clé : matchId + playerId) : qui a joué, et de quel côté.</summary>
public sealed record OlympiadMatchPlayerEntity
{
    public long MatchId { get; init; }
    public long PlayerId { get; init; }

    /// <summary>Vrai côté équipe A, faux côté équipe B.</summary>
    public bool IsTeamA { get; init; }
}

/// <summary>Table <c>olympiad_darts_matches</c> (clé : olympiadId + matchId) : une partie de fléchettes
/// retenue pour l'épreuve fléchettes d'une olympiade.</summary>
public sealed record OlympiadDartsMatchEntity
{
    public long OlympiadId { get; init; }
    public long MatchId { get; init; }
}
