using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

/// <summary>
/// Traduction de la composition d'équipes en ordre de passage.
///
/// C'est le seul endroit qui fait le lien entre ce qu'on règle avant la partie
/// (des équipes, qu'on ordonne) et ce que la partie enregistre (des joueurs, dans
/// un ordre plat). Se tromper ici ne plante rien : la partie démarre et fait
/// simplement jouer la même équipe deux fois de suite, ce qui ne se remarque
/// qu'au bout de plusieurs volées.
/// </summary>
public class TeamOrderTests
{
    [Fact]
    public void Les_equipes_alternent_au_lieu_de_faire_jouer_leurs_membres_a_la_suite()
    {
        string[][] teams = [["Adrien", "Pere"], ["Laura", "Mere"]];

        Assert.Equal(["Adrien", "Laura", "Pere", "Mere"], TeamOrder.InterleaveTeams<string>(teams));
    }

    [Fact]
    public void L_ordre_des_equipes_elles_memes_est_respecte()
    {
        // La composition met l'équipe du bas en premier : c'est elle qui ouvre.
        string[][] teams = [["Laura", "Mere"], ["Adrien", "Pere"]];

        Assert.Equal(["Laura", "Adrien", "Mere", "Pere"], TeamOrder.InterleaveTeams<string>(teams));
    }

    [Fact]
    public void Trois_equipes_de_deux_alternent_sur_six_joueurs()
    {
        string[][] teams = [["A1", "A2"], ["B1", "B2"], ["C1", "C2"]];

        Assert.Equal(["A1", "B1", "C1", "A2", "B2", "C2"], TeamOrder.InterleaveTeams<string>(teams));
    }

    [Fact]
    public void Une_equipe_plus_courte_est_sautee_une_fois_epuisee_sans_decaler_les_autres()
    {
        // Trois contre deux : au troisième tour il ne reste que l'équipe A, qui
        // enchaîne. Aucun joueur ne doit disparaître au passage.
        string[][] teams = [["A1", "A2", "A3"], ["B1", "B2"]];

        Assert.Equal(["A1", "B1", "A2", "B2", "A3"], TeamOrder.InterleaveTeams<string>(teams));
    }

    [Fact]
    public void Chaque_joueur_est_garde_exactement_une_fois()
    {
        int[][] teams = [[1, 2, 3], [4], [5, 6]];

        var order = TeamOrder.InterleaveTeams<int>(teams);

        Assert.Equal(6, order.Count);
        Assert.Equal(new HashSet<int> { 1, 2, 3, 4, 5, 6 }, order.ToHashSet());
    }

    [Fact]
    public void Une_composition_vide_donne_un_ordre_vide_plutot_qu_une_erreur()
    {
        Assert.Empty(TeamOrder.InterleaveTeams<string>([]));
        Assert.Empty(TeamOrder.InterleaveTeams<string>([[], []]));
    }
}
