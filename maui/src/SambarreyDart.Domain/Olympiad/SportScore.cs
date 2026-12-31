namespace SambarreyDart.Domain.Olympiad;

/// <summary>Le score d'une équipe dans une épreuve, tel qu'il a été saisi ou calculé.</summary>
public sealed record SportScore(long TeamId, double Value);

/// <summary>Ce qu'une équipe retire d'une épreuve : sa place, et les points qu'elle rapporte.</summary>
public sealed record SportResult(long TeamId, double Value, int Rank, int Points);

/// <summary>Une place de joueur dans une partie de fléchettes retenue par l'olympiade.</summary>
public sealed record DartsPlacement(long MatchId, long PlayerId, int Rank);
