namespace SambarreyDart.Domain.Game;

/// <summary>Règles du Cricket : fermer 20, 19, 18, 17, 16, 15 et le bull, et marquer sur les chiffres ouverts.</summary>
public static class CricketEngine
{
    public static IReadOnlyList<int> TargetNumbers { get; } = [20, 19, 18, 17, 16, 15, 25];

    /// <summary>
    /// Applique une fléchette du joueur actif.
    /// </summary>
    /// <returns>Les joueurs mis à jour et l'identifiant du vainqueur s'il y en a un.</returns>
    public static (IReadOnlyList<CricketPlayerState> Players, long? WinnerId) ProcessThrow(
        IReadOnlyList<CricketPlayerState> players,
        long activePlayerId,
        int baseValue,
        int multiplier,
        bool isCutThroat)
    {
        // Chiffre hors Cricket : la fléchette ne compte pas.
        if (!TargetNumbers.Contains(baseValue)) return (players, null);

        var activePlayer = players.FirstOrDefault(p => p.PlayerId == activePlayerId);
        if (activePlayer is null) return (players, null);

        var currentMarks = activePlayer.MarksOf(baseValue);

        // Le bull n'a pas de triple : au-delà du double, on retient deux touches.
        var totalHits = baseValue == 25 && multiplier > 2 ? 2 : multiplier;
        var neededToClose = Math.Max(0, 3 - currentMarks);
        var newMarks = Math.Min(3, currentMarks + totalHits);
        var scoringHits = Math.Max(0, totalHits - neededToClose);

        var updatedMarks = new Dictionary<int, int>(activePlayer.Marks.Count + 1);
        foreach (var (number, marks) in activePlayer.Marks) updatedMarks[number] = marks;
        updatedMarks[baseValue] = newMarks;

        // Tous les AUTRES joueurs ont-ils fermé ce chiffre ? (état d'avant la fléchette)
        var areAllOpponentsClosed = players
            .Where(p => p.PlayerId != activePlayerId)
            .All(p => p.IsNumberClosed(baseValue));

        var updatedPlayers = players
            .Select(p => p.PlayerId == activePlayerId ? p with { Marks = updatedMarks } : p)
            .ToList();

        if (scoringHits > 0 && !areAllOpponentsClosed)
        {
            var pointsScored = scoringHits * baseValue;

            if (isCutThroat)
            {
                // Cut-throat : les points vont à tous les ADVERSAIRES qui n'ont pas fermé ce chiffre.
                updatedPlayers = updatedPlayers
                    .Select(p => p.PlayerId != activePlayerId && !p.IsNumberClosed(baseValue)
                        ? p with { Score = p.Score + pointsScored }
                        : p)
                    .ToList();
            }
            else
            {
                // Cricket standard : les points vont au joueur ACTIF.
                updatedPlayers = updatedPlayers
                    .Select(p => p.PlayerId == activePlayerId ? p with { Score = p.Score + pointsScored } : p)
                    .ToList();
            }
        }

        // Vainqueur ?
        var winnerCandidate = updatedPlayers.FirstOrDefault(p => p.PlayerId == activePlayerId);
        long? winnerId = null;

        if (winnerCandidate is not null && winnerCandidate.IsAllClosed())
        {
            if (isCutThroat)
            {
                // Cut-throat : tout fermé ET un score inférieur ou égal à celui de tous les autres.
                var minScore = updatedPlayers.Min(p => p.Score);
                if (winnerCandidate.Score <= minScore) winnerId = activePlayerId;
            }
            else
            {
                // Standard : tout fermé ET un score supérieur ou égal à celui de tous les autres.
                var maxScore = updatedPlayers.Max(p => p.Score);
                if (winnerCandidate.Score >= maxScore) winnerId = activePlayerId;
            }
        }

        return (updatedPlayers, winnerId);
    }
}
