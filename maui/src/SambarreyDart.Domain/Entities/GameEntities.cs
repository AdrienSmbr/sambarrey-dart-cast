namespace SambarreyDart.Domain.Entities;

/// <summary>Horodatage en millisecondes depuis l'époque Unix, le format de l'ancienne base.</summary>
public static class Timestamps
{
    public static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}

/// <summary>Table <c>players</c>.</summary>
public sealed record PlayerEntity
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public string AvatarColorHex { get; init; } = "#FF6200EE";
    public long CreatedAt { get; init; } = Timestamps.Now();

    /// <summary>Phrase dite par la synthèse vocale à son tour, ex. « Au tour du champion Adrien ».
    /// Null = phrase par défaut générique.</summary>
    public string? TurnAnnouncement { get; init; }
}

/// <summary>Table <c>matches</c>.</summary>
public sealed record MatchEntity
{
    public long Id { get; init; }
    public GameType GameType { get; init; }
    public int StartingScore { get; init; } = 501;
    public bool DoubleOut { get; init; } = true;
    public MatchStatus Status { get; init; } = MatchStatus.InProgress;
    public long? WinnerPlayerId { get; init; }
    public long CreatedAt { get; init; } = Timestamps.Now();
    public long? EndedAt { get; init; }
}

/// <summary>Table <c>match_players</c> (clé primaire : matchId + playerId).</summary>
public sealed record MatchPlayerEntity
{
    public long MatchId { get; init; }
    public long PlayerId { get; init; }
    public int OrderPosition { get; init; }
    public int FinalScore { get; init; }
    public bool IsWinner { get; init; }

    /// <summary>Killer seulement : chiffre tiré par le joueur (0 = pas encore tiré).</summary>
    public int KillerTargetNumber { get; init; }

    /// <summary>Modes duo : numéro d'équipe (1, 2, …). 0 = pas d'équipe.</summary>
    public int TeamNumber { get; init; }

    /// <summary>Place finale : 1 = vainqueur, 2 = deuxième… 0 tant que la partie n'est pas finie.
    /// En duo, les coéquipiers partagent la même place.</summary>
    public int FinalRank { get; init; }

    /// <summary>Killer : nombre d'adversaires que ce joueur a sortis dans cette partie.
    /// Figé à la clôture, pas recalculé.</summary>
    public int KillerEliminations { get; init; }

    /// <summary>Killer : ce joueur s'est-il fait sortir dans cette partie ?</summary>
    public bool WasEliminated { get; init; }
}

/// <summary>Table <c>throws</c> : un lancer. Les lancers sont la seule source de vérité d'une partie.</summary>
public sealed record ThrowEntity
{
    public long Id { get; init; }
    public long MatchId { get; init; }
    public long PlayerId { get; init; }
    public int LegIndex { get; init; } = 1;
    public int TurnIndex { get; init; }
    public int DartIndex { get; init; }
    public int BaseValue { get; init; }
    public int Multiplier { get; init; }
    public bool IsBust { get; init; }
    public long Timestamp { get; init; } = Timestamps.Now();
}
