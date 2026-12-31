namespace SambarreyDart.Domain.Game;

/// <summary>
/// État complet de la partie reconstitué à partir du journal des lancers.
///
/// L'égalité se fait par contenu, listes comprises : deux rejeux du même journal sont égaux.
/// </summary>
public sealed record ReplayResult
{
    private static readonly IReadOnlyDictionary<long, int> NoEliminations = new Dictionary<long, int>();

    public IReadOnlyList<PlayerGameState> X01Players { get; init; } = [];
    public IReadOnlyList<CricketPlayerState> CricketPlayers { get; init; } = [];
    public IReadOnlyList<KillerPlayerState> KillerPlayers { get; init; } = [];
    public long ActivePlayerId { get; init; }
    public IReadOnlyList<DartThrowDisplay> CurrentTurnDarts { get; init; } = [];
    public int TurnIndex { get; init; } = 1;
    public string? BustMessage { get; init; }
    public long? WinnerId { get; init; }

    /// <summary>Équipe gagnante en mode duo : c'est elle qui gagne, pas le lanceur seul.</summary>
    public int? WinningTeamNumber { get; init; }

    /// <summary>Killer : joueurs sortis, du premier au dernier éliminé. Le dernier sorti
    /// est le mieux classé des perdants, d'où l'intérêt de garder l'ordre.</summary>
    public IReadOnlyList<long> EliminationOrder { get; init; } = [];

    /// <summary>
    /// Killer : combien d'adversaires chaque joueur a sortis.
    ///
    /// Se déduit du rejeu et de lui seul : la base ne garde que les fléchettes,
    /// et rien dedans ne dit qui visait qui. D'où la mise de côté à la clôture
    /// de la partie (<c>match_players.killerEliminations</c>) : après le lancer
    /// gagnant, le rejeu s'arrête et l'information ne serait plus calculable.
    /// </summary>
    public IReadOnlyDictionary<long, int> EliminationsByPlayer { get; init; } = NoEliminations;

    public bool Equals(ReplayResult? other) =>
        other is not null
        && ActivePlayerId == other.ActivePlayerId
        && TurnIndex == other.TurnIndex
        && BustMessage == other.BustMessage
        && WinnerId == other.WinnerId
        && WinningTeamNumber == other.WinningTeamNumber
        && StructuralEquality.SequenceEqual(X01Players, other.X01Players)
        && StructuralEquality.SequenceEqual(CricketPlayers, other.CricketPlayers)
        && StructuralEquality.SequenceEqual(KillerPlayers, other.KillerPlayers)
        && StructuralEquality.SequenceEqual(CurrentTurnDarts, other.CurrentTurnDarts)
        && StructuralEquality.SequenceEqual(EliminationOrder, other.EliminationOrder)
        && StructuralEquality.DictionaryEqual(EliminationsByPlayer, other.EliminationsByPlayer);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(ActivePlayerId);
        hash.Add(TurnIndex);
        hash.Add(BustMessage);
        hash.Add(WinnerId);
        hash.Add(WinningTeamNumber);
        hash.Add(StructuralEquality.SequenceHash(X01Players));
        hash.Add(StructuralEquality.SequenceHash(CricketPlayers));
        hash.Add(StructuralEquality.SequenceHash(KillerPlayers));
        hash.Add(StructuralEquality.SequenceHash(CurrentTurnDarts));
        hash.Add(StructuralEquality.SequenceHash(EliminationOrder));
        hash.Add(StructuralEquality.DictionaryHash(EliminationsByPlayer));
        return hash.ToHashCode();
    }
}
