namespace SambarreyDart.Domain.Game;

/// <summary>
/// Killer classique : on gagne des barres en touchant son chiffre, trois barres font un Killer,
/// et seul un Killer peut retirer des barres aux autres. Sorti quand on passe sous zéro.
/// </summary>
public static class KillerEngine
{
    /// <returns>Les joueurs mis à jour et l'identifiant du vainqueur s'il n'en reste qu'un.</returns>
    public static (IReadOnlyList<KillerPlayerState> Players, long? WinnerId) ProcessThrow(
        IReadOnlyList<KillerPlayerState> players,
        long activePlayerId,
        int baseValue,
        int multiplier)
    {
        var activePlayer = players.FirstOrDefault(p => p.PlayerId == activePlayerId);
        if (activePlayer is null) return (players, null);
        if (activePlayer.IsEliminated || baseValue == 0) return (players, CheckWinner(players));

        var updatedPlayers = players.ToList();
        var targetPlayerIndex = updatedPlayers.FindIndex(p => p.TargetNumber == baseValue && !p.IsEliminated);

        if (targetPlayerIndex != -1)
        {
            var targetPlayer = updatedPlayers[targetPlayerIndex];

            if (targetPlayer.PlayerId == activePlayerId)
            {
                // CAS 1 : viser son propre chiffre.
                var activeIndex = updatedPlayers.FindIndex(p => p.PlayerId == activePlayerId);
                if (activePlayer.IsKiller)
                {
                    // PÉNALITÉ : un Killer qui touche son propre chiffre perd une barre, et donc son statut.
                    var newTouches = Math.Max(0, activePlayer.Touches - 1);
                    updatedPlayers[activeIndex] = activePlayer with
                    {
                        Touches = newTouches,
                        IsKiller = newTouches >= 3,
                    };
                }
                else
                {
                    // Un non-Killer qui touche son propre chiffre gagne des barres.
                    var newTouches = activePlayer.Touches + multiplier;
                    updatedPlayers[activeIndex] = activePlayer with
                    {
                        Touches = newTouches,
                        IsKiller = newTouches >= 3,
                    };
                }
            }
            else
            {
                // CAS 2 : viser le chiffre d'un autre joueur.
                if (activePlayer.IsKiller)
                {
                    // Un Killer touche un adversaire : il lui ENLÈVE des barres.
                    // Le seuil de sortie est -1, pas 0 : tomber pile à zéro ne suffit pas.
                    var newTouches = targetPlayer.Touches - multiplier;
                    var isEliminated = newTouches <= -1;
                    var stillKiller = newTouches >= 3 && !isEliminated;

                    updatedPlayers[targetPlayerIndex] = targetPlayer with
                    {
                        Touches = Math.Max(0, newTouches),
                        IsKiller = stillKiller,
                        IsEliminated = isEliminated,
                    };
                }
                else
                {
                    // Un NON-Killer touche un adversaire : il lui RAJOUTE des barres.
                    var newTouches = targetPlayer.Touches + multiplier;
                    updatedPlayers[targetPlayerIndex] = targetPlayer with
                    {
                        Touches = newTouches,
                        IsKiller = newTouches >= 3,
                    };
                }
            }
        }

        return (updatedPlayers, CheckWinner(updatedPlayers));
    }

    private static long? CheckWinner(IReadOnlyList<KillerPlayerState> players)
    {
        long? survivor = null;
        var aliveCount = 0;
        foreach (var player in players)
        {
            if (player.IsEliminated) continue;
            aliveCount++;
            survivor ??= player.PlayerId;
        }
        return aliveCount == 1 ? survivor : null;
    }
}
