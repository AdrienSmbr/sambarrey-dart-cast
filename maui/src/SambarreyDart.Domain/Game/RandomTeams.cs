namespace SambarreyDart.Domain.Game;

/// <summary>Tirage au sort des équipes d'une olympiade.</summary>
public static class RandomTeams
{
    /// <summary>
    /// Répartit des joueurs en équipes d'une taille donnée, au hasard.
    ///
    /// Le nombre d'équipes se déduit de la taille demandée, pas l'inverse : on dit
    /// « des équipes de deux », pas « quatre équipes ». Le reste ne forme jamais une
    /// équipe à part (un doublon perdu tout seul dans son coin) : il grossit d'un
    /// membre les premières équipes plutôt que d'en créer une trop petite. Avec 7
    /// joueurs par équipes de 2 : une équipe de 3, deux équipes de 2, jamais une
    /// équipe de 2 en trop et un joueur livré à lui-même.
    /// </summary>
    /// <param name="playerIds">Joueurs à répartir.</param>
    /// <param name="teamSize">Taille visée ; au moins un membre.</param>
    /// <param name="random">Source de hasard ; <see cref="Random.Shared"/> par défaut.</param>
    public static IReadOnlyList<IReadOnlyList<long>> RandomOlympiadTeams(
        IReadOnlyList<long> playerIds,
        int teamSize,
        Random? random = null)
    {
        if (teamSize < 1)
        {
            throw new ArgumentException("La taille d'équipe doit être d'au moins un joueur.", nameof(teamSize));
        }
        if (playerIds.Count == 0) return [];

        var shuffled = playerIds.ToArray();
        (random ?? Random.Shared).Shuffle(shuffled);

        var teamCount = Math.Max(1, shuffled.Length / teamSize);
        var teams = new List<long>[teamCount];
        for (var i = 0; i < teamCount; i++) teams[i] = [];

        // Distribution façon « donne de cartes » : chaque joueur part dans l'équipe
        // suivante, en boucle. Les premières équipes de la boucle récupèrent le
        // reste, une par une, jamais plus d'une de différence entre deux équipes.
        for (var index = 0; index < shuffled.Length; index++) teams[index % teamCount].Add(shuffled[index]);

        return teams;
    }
}
