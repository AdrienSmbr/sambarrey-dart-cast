using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Game;

/// <summary>Bilan d'un joueur sur une partie terminée, tel qu'affiché dans le détail d'historique.</summary>
public sealed record MatchPlayerStats
{
    public required long PlayerId { get; init; }
    public required string Name { get; init; }
    public required string AvatarColorHex { get; init; }
    public required bool IsWinner { get; init; }
    public required int TotalDarts { get; init; }
    public required int TotalScore { get; init; }

    /// <summary>Points par fléchette.</summary>
    public required float Ppd { get; init; }

    /// <summary>Points par volée (trois fléchettes).</summary>
    public required float Ppr { get; init; }

    public required int BestTurnScore { get; init; }
    public required int Triples { get; init; }
    public required int Doubles { get; init; }
    public required int Zeros { get; init; }

    /// <summary>Part des fléchettes à zéro, en pourcentage (0 à 100).</summary>
    public required float ZeroRatio { get; init; }

    public required int Busts { get; init; }
    public required string? CheckoutDart { get; init; }

    /// <summary>Fléchettes ayant réellement eu un effet dans ce mode.</summary>
    public required int UsefulHits { get; init; }

    /// <summary>Volées de 3 fléchettes sans le moindre effet.</summary>
    public required int EmptyTurns { get; init; }
}

/// <summary>Une volée de la partie, dans l'ordre où elle a été jouée.</summary>
public sealed record MatchTurn
{
    public required int TurnIndex { get; init; }
    public required long PlayerId { get; init; }
    public required string PlayerName { get; init; }
    public required string AvatarColorHex { get; init; }
    public required IReadOnlyList<ThrowEntity> Darts { get; init; }
    public required int TurnScore { get; init; }
    public required bool HasBust { get; init; }

    /// <summary>Score restant après la volée, au X01 seulement.</summary>
    public required int? RemainingScoreAfter { get; init; }

    public bool Equals(MatchTurn? other) =>
        other is not null
        && TurnIndex == other.TurnIndex
        && PlayerId == other.PlayerId
        && PlayerName == other.PlayerName
        && AvatarColorHex == other.AvatarColorHex
        && TurnScore == other.TurnScore
        && HasBust == other.HasBust
        && RemainingScoreAfter == other.RemainingScoreAfter
        && StructuralEquality.SequenceEqual(Darts, other.Darts);

    public override int GetHashCode() => HashCode.Combine(
        TurnIndex, PlayerId, PlayerName, AvatarColorHex, TurnScore, HasBust, RemainingScoreAfter,
        StructuralEquality.SequenceHash(Darts));
}

public sealed record MatchAnalysisResult(
    IReadOnlyList<MatchPlayerStats> PlayerStats,
    IReadOnlyList<MatchTurn> Turns)
{
    public bool Equals(MatchAnalysisResult? other) =>
        other is not null
        && StructuralEquality.SequenceEqual(PlayerStats, other.PlayerStats)
        && StructuralEquality.SequenceEqual(Turns, other.Turns);

    public override int GetHashCode() => HashCode.Combine(
        StructuralEquality.SequenceHash(PlayerStats),
        StructuralEquality.SequenceHash(Turns));
}
