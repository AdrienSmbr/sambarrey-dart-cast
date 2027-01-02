namespace SambarreyDart.Domain.Game;

/// <summary>
/// Killer compétitif : pas de statut de tueur, tout le monde peut attaquer dès le départ.
/// Chacun démarre avec <see cref="CompetitiveStartingLives"/> vies, en perd quand un adversaire
/// touche son chiffre, et en regagne en touchant le sien.
///
/// En duo, <b>chaque chiffre garde ses propres vies</b> : une équipe de deux a donc
/// deux chiffres et deux fois cinq vies, pas un lot commun. Éliminer un chiffre
/// ne sort pas l'équipe, il lui retire une cible : elle continue avec celui qui
/// reste, et c'est bien tout l'intérêt du mode : on choisit lequel des deux
/// abattre en premier.
///
/// Le duo ne change donc que trois choses, et le reste est le compétitif à la lettre :
/// <list type="bullet">
/// <item>toucher le chiffre d'un <b>coéquipier</b> le soigne, comme le sien propre ;</item>
/// <item>un chiffre abattu ne met pas son joueur dehors : l'équipe garde ses deux
/// lanceurs tant qu'il lui reste une cible, et c'est elle qui joue son tour ;</item>
/// <item>la partie s'arrête quand il ne reste qu'une <b>équipe</b> debout, pas un joueur.</item>
/// </list>
/// </summary>
public static class KillerCompetitiveEngine
{
    public const int CompetitiveStartingLives = 5;

    private static readonly IReadOnlyDictionary<long, int> NoTeams = new Dictionary<long, int>();

    /// <param name="teamByPlayerId">Numéro d'équipe de chaque joueur. Vide (ou null) en solo :
    /// chacun est alors son propre camp.</param>
    /// <returns>Les joueurs mis à jour et l'identifiant du vainqueur s'il y en a un.</returns>
    public static (IReadOnlyList<KillerPlayerState> Players, long? WinnerId) ProcessThrow(
        IReadOnlyList<KillerPlayerState> players,
        long activePlayerId,
        int baseValue,
        int multiplier,
        IReadOnlyDictionary<long, int>? teamByPlayerId = null)
    {
        var teams = teamByPlayerId ?? NoTeams;

        if (!players.Any(p => p.PlayerId == activePlayerId)) return (players, null);

        // On lance tant que son camp tient : en duo, perdre son chiffre ne met
        // pas dehors, l'équipe continue à deux sur la cible qui lui reste. En
        // solo le camp se réduit au joueur, donc la règle est inchangée.
        if (!IsCampAlive(players, activePlayerId, teams) || baseValue == 0)
        {
            return (players, CheckWinner(players, teams));
        }

        var targetIndex = -1;
        for (var i = 0; i < players.Count; i++)
        {
            if (players[i].TargetNumber == baseValue && !players[i].IsEliminated)
            {
                targetIndex = i;
                break;
            }
        }
        if (targetIndex == -1) return (players, CheckWinner(players, teams));

        var target = players[targetIndex];
        var updated = players.ToList();

        // Le camp décide si le coup soigne ou blesse ; les vies, elles, restent
        // attachées au chiffre touché et à lui seul.
        var sameCamp = CampOf(target.PlayerId, teams) == CampOf(activePlayerId, teams);

        if (sameCamp)
        {
            // Pas de plafond : soigner son chiffre est le seul moyen de tenir,
            // et une limite arbitraire punissait exactement le joueur qui
            // s'acharne sur sa propre cible. Vingt, cinquante vies : c'est un
            // choix de jeu, pas un débordement.
            updated[targetIndex] = target with { Touches = target.Touches + multiplier };
        }
        else
        {
            var remainingLives = target.Touches - multiplier;
            updated[targetIndex] = target with
            {
                Touches = Math.Max(0, remainingLives),
                IsEliminated = remainingLives <= 0,
            };
        }

        return (updated, CheckWinner(updated, teams));
    }

    /// <summary>
    /// Vrai tant que le camp de <paramref name="playerId"/> a encore au moins un chiffre debout.
    ///
    /// Sert aussi à l'ordre de passage : c'est ce qui distingue « ce joueur a
    /// perdu son chiffre » de « cette équipe est sortie ».
    /// </summary>
    public static bool IsCampAlive(
        IReadOnlyList<KillerPlayerState> players,
        long playerId,
        IReadOnlyDictionary<long, int>? teamByPlayerId)
    {
        var teams = teamByPlayerId ?? NoTeams;
        var camp = CampOf(playerId, teams);
        foreach (var player in players)
        {
            if (!player.IsEliminated && CampOf(player.PlayerId, teams) == camp) return true;
        }
        return false;
    }

    /// <summary>
    /// Le camp d'un joueur : son équipe en duo, lui-même en solo.
    ///
    /// Les numéros d'équipe sont décalés en négatif pour ne jamais entrer en
    /// collision avec un identifiant de joueur, toujours strictement positif.
    /// </summary>
    private static long CampOf(long playerId, IReadOnlyDictionary<long, int> teamByPlayerId) =>
        teamByPlayerId.TryGetValue(playerId, out var team) ? -(long)team : playerId;

    /// <summary>
    /// Le vainqueur, ou null tant que la partie continue.
    ///
    /// On compte les <b>camps</b> encore debout et non les joueurs : en duo, une
    /// équipe dont les deux chiffres tiennent encore laisserait sinon croire que
    /// la partie n'est pas finie alors qu'elle a déjà gagné. Le joueur rendu est
    /// le premier survivant de ce camp : l'écran de victoire annonce l'équipe.
    /// </summary>
    private static long? CheckWinner(
        IReadOnlyList<KillerPlayerState> players,
        IReadOnlyDictionary<long, int> teamByPlayerId)
    {
        if (players.Count <= 1) return null;

        long? firstAlive = null;
        long firstCamp = 0;
        foreach (var player in players)
        {
            if (player.IsEliminated) continue;

            var camp = CampOf(player.PlayerId, teamByPlayerId);
            if (firstAlive is null)
            {
                firstAlive = player.PlayerId;
                firstCamp = camp;
            }
            else if (camp != firstCamp)
            {
                // Deux camps debout : la partie continue.
                return null;
            }
        }
        return firstAlive;
    }
}
