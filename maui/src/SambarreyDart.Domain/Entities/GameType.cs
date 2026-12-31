namespace SambarreyDart.Domain.Entities;

/// <summary>Les modes de jeu. Le nom stocké en base (<see cref="GameTypeExtensions.StorageName"/>)
/// est celui de l'ancienne app Android : il ne doit jamais changer, les parties déjà jouées le portent.</summary>
public enum GameType
{
    X01_301,
    X01_501,
    Cricket,
    Killer,

    /// <summary>301/501 joué en équipes : mêmes règles, seul l'affichage regroupe les joueurs.</summary>
    X01Team,

    /// <summary>Cricket joué en équipes : mêmes règles, affichage par équipe.</summary>
    CricketTeam,

    /// <summary>Killer compétitif : chacun démarre avec 5 vies, on retire des vies aux autres
    /// en touchant leur chiffre, on en regagne en touchant le sien.</summary>
    KillerCompetitive,

    /// <summary>
    /// Killer compétitif en équipes : chacun garde son chiffre et ses cinq vies.
    /// Abattre un chiffre ne sort pas l'équipe ; elle n'est battue qu'une fois ses deux chiffres à terre.
    /// Toucher le chiffre d'un coéquipier le soigne, et la partie s'arrête sur la dernière équipe debout.
    /// </summary>
    KillerCompetitiveTeam,
}

public enum MatchStatus
{
    InProgress,
    Completed,
    Abandoned,
}

public static class GameTypeExtensions
{
    public static bool IsX01(this GameType type) =>
        type is GameType.X01_301 or GameType.X01_501 or GameType.X01Team;

    public static bool IsCricket(this GameType type) =>
        type is GameType.Cricket or GameType.CricketTeam;

    public static bool IsKiller(this GameType type) =>
        type is GameType.Killer or GameType.KillerCompetitive or GameType.KillerCompetitiveTeam;

    /// <summary>Vrai pour les deux variantes compétitives : mêmes règles de vies.</summary>
    public static bool IsCompetitiveKiller(this GameType type) =>
        type is GameType.KillerCompetitive or GameType.KillerCompetitiveTeam;

    public static bool IsTeamMode(this GameType type) =>
        type is GameType.X01Team or GameType.CricketTeam or GameType.KillerCompetitiveTeam;

    public static string Label(this GameType type) => type switch
    {
        GameType.X01_301 => "301",
        GameType.X01_501 => "501",
        GameType.Cricket => "Cricket",
        GameType.Killer => "Killer",
        GameType.X01Team => "301 / 501 duo",
        GameType.CricketTeam => "Cricket duo",
        GameType.KillerCompetitive => "Killer compétitif",
        GameType.KillerCompetitiveTeam => "Killer compétitif duo",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    /// <summary>Nom persisté en base (colonne <c>matches.gameType</c>), identique à l'app Android.</summary>
    public static string StorageName(this GameType type) => type switch
    {
        GameType.X01_301 => "X01_301",
        GameType.X01_501 => "X01_501",
        GameType.Cricket => "CRICKET",
        GameType.Killer => "KILLER",
        GameType.X01Team => "X01_TEAM",
        GameType.CricketTeam => "CRICKET_TEAM",
        GameType.KillerCompetitive => "KILLER_COMPETITIVE",
        GameType.KillerCompetitiveTeam => "KILLER_COMPETITIVE_TEAM",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public static GameType ParseGameType(string storageName) => storageName switch
    {
        "X01_301" => GameType.X01_301,
        "X01_501" => GameType.X01_501,
        "CRICKET" => GameType.Cricket,
        "KILLER" => GameType.Killer,
        "X01_TEAM" => GameType.X01Team,
        "CRICKET_TEAM" => GameType.CricketTeam,
        "KILLER_COMPETITIVE" => GameType.KillerCompetitive,
        "KILLER_COMPETITIVE_TEAM" => GameType.KillerCompetitiveTeam,
        _ => throw new ArgumentException($"Mode de jeu inconnu : {storageName}", nameof(storageName)),
    };

    public static string StorageName(this MatchStatus status) => status switch
    {
        MatchStatus.InProgress => "IN_PROGRESS",
        MatchStatus.Completed => "COMPLETED",
        MatchStatus.Abandoned => "ABANDONED",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    public static MatchStatus ParseMatchStatus(string storageName) => storageName switch
    {
        "IN_PROGRESS" => MatchStatus.InProgress,
        "COMPLETED" => MatchStatus.Completed,
        "ABANDONED" => MatchStatus.Abandoned,
        _ => throw new ArgumentException($"Statut de partie inconnu : {storageName}", nameof(storageName)),
    };
}
