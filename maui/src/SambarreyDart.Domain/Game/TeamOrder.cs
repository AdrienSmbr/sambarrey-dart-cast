namespace SambarreyDart.Domain.Game;

/// <summary>
/// Ordre de passage déduit d'une composition d'équipes.
///
/// Le moteur ne connaît pas les équipes au moment de désigner le lanceur : il
/// parcourt les joueurs dans l'ordre où la partie les a enregistrés, et lit
/// ensuite l'équipe de celui qui lance (voir <see cref="GameReplay"/>). Ranger les
/// coéquipiers côte à côte dans cette liste ferait donc jouer la même équipe
/// deux ou trois fois d'affilée.
///
/// D'où cet entrelacement : premier de chaque équipe, puis deuxième de chaque
/// équipe, et ainsi de suite. C'est ce qui permet de composer et de réordonner
/// <i>des équipes</i> dans l'écran de préparation tout en enregistrant <i>des joueurs</i>
/// dans le bon ordre.
///
/// Les équipes inégales ne décalent rien : une équipe à court de membres est
/// simplement sautée aux tours suivants, les autres continuent d'alterner.
/// </summary>
public static class TeamOrder
{
    /// <param name="teams">Les équipes dans leur ordre de passage, chacune avec ses membres
    /// dans l'ordre où ils lancent au sein de l'équipe.</param>
    public static IReadOnlyList<T> InterleaveTeams<T>(IReadOnlyList<IReadOnlyList<T>> teams)
    {
        var rounds = 0;
        foreach (var team in teams) rounds = Math.Max(rounds, team.Count);

        var order = new List<T>();
        for (var round = 0; round < rounds; round++)
        {
            foreach (var team in teams)
            {
                if (round < team.Count) order.Add(team[round]);
            }
        }
        return order;
    }
}
