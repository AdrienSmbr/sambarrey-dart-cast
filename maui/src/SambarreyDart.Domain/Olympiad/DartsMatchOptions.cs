using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Olympiad;

/// <summary>
/// Les parties proposées pour l'épreuve fléchettes.
///
/// Le calcul se fait en deux temps parce qu'une requête s'intercale : on choisit
/// d'abord les parties visibles (<see cref="VisibleMatches"/>), on charge leur
/// composition, puis on fabrique les lignes (<see cref="Build"/>).
/// </summary>
public static class DartsMatchOptions
{
    /// <summary>Nombre de parties récentes proposées, en plus de celles déjà cochées.</summary>
    public const int RecentMatchCount = 40;

    /// <summary>
    /// Les parties à proposer, de la plus récente à la plus ancienne.
    ///
    /// Seulement les parties terminées : une partie en cours n'a pas de places
    /// définitives, elle ne rapporterait donc rien avant sa fin et referait bouger
    /// le classement à la volée. Limitées aux plus récentes, parce que c'est bien
    /// dans celles-là qu'on va chercher les parties d'une olympiade, plus une
    /// partie déjà retenue, même ancienne, qu'il faut pouvoir décocher.
    /// </summary>
    /// <param name="matches">Toutes les parties, dans l'ordre rendu par la base (les plus récentes d'abord).</param>
    /// <param name="selectedIds">Identifiants des parties déjà retenues par l'olympiade.</param>
    public static IReadOnlyList<MatchEntity> VisibleMatches(
        IReadOnlyList<MatchEntity> matches,
        IReadOnlySet<long> selectedIds)
    {
        var completed = matches.Where(match => match.Status == MatchStatus.Completed).ToList();

        return completed.Take(RecentMatchCount)
            .Concat(completed.Where(match => selectedIds.Contains(match.Id)))
            .DistinctBy(match => match.Id)
            .OrderByDescending(match => match.CreatedAt)
            .ToList();
    }

    /// <summary>Les lignes à afficher pour les parties visibles.</summary>
    /// <param name="visible">Le résultat de <see cref="VisibleMatches"/>.</param>
    /// <param name="playersByMatch">Composition de chaque partie visible, par identifiant de partie.</param>
    /// <param name="playersById">Tous les joueurs connus, par identifiant.</param>
    /// <param name="selectedIds">Identifiants des parties déjà retenues par l'olympiade.</param>
    public static IReadOnlyList<DartsMatchOption> Build(
        IReadOnlyList<MatchEntity> visible,
        IReadOnlyDictionary<long, IReadOnlyList<MatchPlayerEntity>> playersByMatch,
        IReadOnlyDictionary<long, PlayerEntity> playersById,
        IReadOnlySet<long> selectedIds)
    {
        var options = new List<DartsMatchOption>(visible.Count);
        foreach (var match in visible)
        {
            var names = new List<string>();
            if (playersByMatch.TryGetValue(match.Id, out var matchPlayers))
            {
                foreach (var matchPlayer in matchPlayers.OrderBy(player => player.OrderPosition))
                {
                    if (playersById.TryGetValue(matchPlayer.PlayerId, out var player)) names.Add(player.Name);
                }
            }

            string? winnerName = null;
            if (match.WinnerPlayerId is { } winnerId && playersById.TryGetValue(winnerId, out var winner))
            {
                winnerName = winner.Name;
            }

            options.Add(new DartsMatchOption(
                Match: match,
                PlayerNames: names,
                WinnerName: winnerName,
                IsSelected: selectedIds.Contains(match.Id)));
        }

        return options;
    }
}
