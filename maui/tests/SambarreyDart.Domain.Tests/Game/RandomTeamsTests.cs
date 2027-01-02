using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

/// <summary>
/// Répartition aléatoire des équipes d'une olympiade.
///
/// Le hasard lui-même ne se teste pas ; ce qui se teste, c'est la forme des
/// équipes qu'il produit : tout le monde réparti, jamais un joueur seul dans
/// son équipe faute de reste, jamais deux équipes qui diffèrent de plus d'un
/// membre.
/// </summary>
public class RandomTeamsTests
{
    private static readonly long[] Players = [1, 2, 3, 4, 5, 6, 7];

    private static long[] Range(long first, long last) =>
        Enumerable.Range((int)first, (int)(last - first + 1)).Select(i => (long)i).ToArray();

    [Fact]
    public void Chaque_joueur_se_retrouve_dans_exactement_une_equipe()
    {
        var teams = RandomTeams.RandomOlympiadTeams(Players, teamSize: 2, random: new Random(0));

        Assert.Equal(Players.ToHashSet(), teams.SelectMany(t => t).ToHashSet());
        Assert.Equal(Players.Length, teams.Sum(t => t.Count));
    }

    [Fact]
    public void Un_reste_impair_grossit_une_equipe_au_lieu_de_former_une_equipe_d_un_seul_joueur()
    {
        // 7 joueurs par équipes de 2 : trois équipes, l'une des trois à 3,
        // jamais une quatrième équipe d'un seul joueur.
        var teams = RandomTeams.RandomOlympiadTeams(Players, teamSize: 2, random: new Random(0));

        Assert.Equal(3, teams.Count);
        Assert.Equal([2, 2, 3], teams.Select(t => t.Count).Order());
    }

    [Fact]
    public void Les_tailles_d_equipe_ne_different_jamais_de_plus_d_un_membre()
    {
        var teams = RandomTeams.RandomOlympiadTeams(Range(1, 10), teamSize: 3, random: new Random(1));

        var sizes = teams.Select(t => t.Count).ToArray();
        Assert.True(sizes.Max() - sizes.Min() <= 1, $"tailles éloignées : {string.Join(", ", sizes)}");
    }

    [Fact]
    public void Un_partage_exact_donne_des_equipes_de_la_taille_demandee_sans_equipe_de_reste()
    {
        var teams = RandomTeams.RandomOlympiadTeams(Range(1, 8), teamSize: 2, random: new Random(0));

        Assert.Equal(4, teams.Count);
        Assert.All(teams, t => Assert.Equal(2, t.Count));
    }

    [Fact]
    public void Moins_de_joueurs_que_la_taille_demandee_forme_quand_meme_une_seule_equipe()
    {
        var teams = RandomTeams.RandomOlympiadTeams([1, 2], teamSize: 5, random: new Random(0));

        var team = Assert.Single(teams);
        Assert.Equal(new HashSet<long> { 1, 2 }, team.ToHashSet());
    }

    [Fact]
    public void Aucun_joueur_aucune_equipe()
    {
        Assert.Empty(RandomTeams.RandomOlympiadTeams([], teamSize: 2));
    }

    [Fact]
    public void Une_taille_d_equipe_inferieure_a_un_est_refusee()
    {
        Assert.Throws<ArgumentException>(() => RandomTeams.RandomOlympiadTeams(Players, teamSize: 0));
    }

    // ------------------------------------------------- Compléments (absents du Kotlin)

    [Fact]
    public void La_meme_graine_donne_le_meme_tirage_et_la_liste_d_origine_n_est_pas_melangee()
    {
        long[] players = [1, 2, 3, 4, 5, 6, 7];

        var first = RandomTeams.RandomOlympiadTeams(players, teamSize: 2, random: new Random(42));
        var second = RandomTeams.RandomOlympiadTeams(players, teamSize: 2, random: new Random(42));

        Assert.Equal(first.Select(t => t.ToArray()), second.Select(t => t.ToArray()));
        Assert.Equal([1L, 2L, 3L, 4L, 5L, 6L, 7L], players);
    }

    [Fact]
    public void Sans_source_de_hasard_fournie_tout_le_monde_est_quand_meme_reparti()
    {
        var teams = RandomTeams.RandomOlympiadTeams(Range(1, 9), teamSize: 3);

        Assert.Equal(3, teams.Count);
        Assert.Equal(Range(1, 9), teams.SelectMany(t => t).Order());
    }
}
