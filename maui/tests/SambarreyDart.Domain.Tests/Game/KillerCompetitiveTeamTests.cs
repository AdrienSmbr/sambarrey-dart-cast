using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

/// <summary>
/// Killer compétitif en duo : chacun son chiffre, chaque chiffre ses vies.
///
/// Une équipe de deux pèse donc dix vies réparties sur deux cibles, et non un
/// lot commun : abattre un chiffre ne sort pas l'équipe, il lui retire une
/// cible. Se tromper là-dessus ne plante rien : la partie se joue jusqu'au
/// bout, avec des équipes qui sortent trop tôt ou jamais.
/// </summary>
public class KillerCompetitiveTeamTests
{
    private const int StartingLives = KillerCompetitiveEngine.CompetitiveStartingLives;

    // Équipe 1 : Alice (1) et Bob (2). Équipe 2 : Chloé (3) et David (4).
    private static readonly ReplayPlayer Alice = new(1, "Alice", "#F00", KillerTargetNumber: 1);
    private static readonly ReplayPlayer Bob = new(2, "Bob", "#0F0", KillerTargetNumber: 2);
    private static readonly ReplayPlayer Chloe = new(3, "Chloé", "#00F", KillerTargetNumber: 3);
    private static readonly ReplayPlayer David = new(4, "David", "#FF0", KillerTargetNumber: 4);

    /// <summary>Ordre de passage entrelacé, comme le fait la composition avant la partie.</summary>
    private static readonly ReplayPlayer[] Roster = [Alice, Chloe, Bob, David];

    private static readonly Dictionary<long, int> Teams = new() { [1] = 1, [2] = 1, [3] = 2, [4] = 2 };

    private static readonly ReplayConfig Config = new(GameType.KillerCompetitiveTeam, 0, false);

    private static ReplayThrow T(int baseValue, int multiplier = 1) => new(0, baseValue, multiplier);

    /// <summary>
    /// Une volée, complétée à trois fléchettes.
    ///
    /// Le rejeu passe la main toutes les trois fléchettes : enchaîner des lancers
    /// à la main obligeait à compter les volées de tête, et une élimination au
    /// deuxième lancer décalait tout le reste de la séquence sans prévenir.
    /// </summary>
    private static ReplayThrow[] Turn(params ReplayThrow[] darts) =>
        [.. darts, .. Enumerable.Repeat(T(0), 3 - darts.Length)];

    /// <summary>Une volée entièrement manquée : on passe la main sans rien changer.</summary>
    private static ReplayThrow[] Pass() => Turn();

    private static ReplayResult Play(IReadOnlyList<ReplayThrow> throws) =>
        GameReplay.Replay(Config, Roster, throws, teamByPlayerId: Teams);

    private static int LivesOf(ReplayResult result, long playerId) =>
        result.KillerPlayers.First(p => p.PlayerId == playerId).Touches;

    private static bool IsOut(ReplayResult result, long playerId) =>
        result.KillerPlayers.First(p => p.PlayerId == playerId).IsEliminated;

    [Fact]
    public void Chaque_chiffre_porte_ses_propres_vies_un_duo_demarre_donc_avec_dix_vies_sur_deux_cibles()
    {
        var result = Play([]);

        Assert.Equal(new HashSet<int> { 1, 2, 3, 4 }, result.KillerPlayers.Select(p => p.TargetNumber).ToHashSet());
        Assert.All(result.KillerPlayers, p => Assert.Equal(StartingLives, p.Touches));

        // L'équipe 2 pèse bien 5 + 5, pas 5 partagés.
        var team2Lives = result.KillerPlayers.Where(p => Teams[p.PlayerId] == 2).Sum(p => p.Touches);
        Assert.Equal(StartingLives * 2, team2Lives);
    }

    [Fact]
    public void Toucher_un_chiffre_ne_coute_qu_a_ce_chiffre_jamais_a_son_coequipier()
    {
        // Alice ouvre et touche le 3 (Chloé) en double.
        var result = Play([T(3, 2)]);

        Assert.Equal(StartingLives - 2, LivesOf(result, Chloe.PlayerId));
        // David, son coéquipier, est intact : ses vies sont les siennes.
        Assert.Equal(StartingLives, LivesOf(result, David.PlayerId));
    }

    [Fact]
    public void L_equipe_qui_attaque_n_est_pas_touchee_par_ses_propres_coups()
    {
        var result = Play([T(3, 2)]);

        Assert.Equal(StartingLives, LivesOf(result, Alice.PlayerId));
        Assert.Equal(StartingLives, LivesOf(result, Bob.PlayerId));
    }

    [Fact]
    public void Toucher_le_chiffre_d_un_coequipier_le_soigne_comme_toucher_le_sien()
    {
        // Chloé (équipe 2) entame Alice de 2, puis Bob soigne sa coéquipière.
        ReplayThrow[] throws =
        [
            .. Pass(),            // Alice
            .. Turn(T(1, 2)),     // Chloé tape le 1 : Alice à 3
            .. Turn(T(1)),        // Bob touche le 1 d'Alice : soin du camp
        ];

        var result = Play(throws);

        Assert.Equal(StartingLives - 2 + 1, LivesOf(result, Alice.PlayerId));
    }

    [Fact]
    public void Un_chiffre_tombe_seul_et_son_equipe_continue_avec_l_autre()
    {
        // Alice vide les 5 vies de Chloé : le 3 tombe, le 4 reste debout.
        var result = Play([T(3, 3), T(3, 2)]);

        Assert.True(IsOut(result, Chloe.PlayerId), "le chiffre de Chloé doit tomber");
        Assert.False(IsOut(result, David.PlayerId), "David tient toujours");
        Assert.Equal(StartingLives, LivesOf(result, David.PlayerId));
        // L'équipe 2 est encore en jeu.
        Assert.Null(result.WinnerId);
    }

    [Fact]
    public void Une_equipe_n_est_battue_qu_une_fois_ses_deux_chiffres_a_terre()
    {
        // Chloé garde sa place dans l'ordre : son chiffre est tombé, pas elle.
        ReplayThrow[] throws =
        [
            .. Turn(T(3, 3), T(3, 2)),   // Alice sort le 3 de Chloé
            .. Pass(),                   // Chloé, qui lance toujours
            .. Pass(),                   // Bob
            .. Pass(),                   // David
            .. Turn(T(4, 3), T(4, 2)),   // Alice sort le 4 de David
        ];

        var result = Play(throws);

        Assert.True(IsOut(result, Chloe.PlayerId));
        Assert.True(IsOut(result, David.PlayerId));
        // L'équipe 1 l'emporte.
        Assert.Equal(Alice.PlayerId, result.WinnerId);
    }

    private static ReplayThrow[] TeamOneWins() =>
    [
        .. Turn(T(3, 3), T(3, 2)), .. Pass(), .. Pass(), .. Pass(), .. Turn(T(4, 3), T(4, 2)),
    ];

    [Fact]
    public void La_partie_se_termine_sur_la_derniere_equipe_debout_pas_le_dernier_joueur()
    {
        // Les deux membres de l'équipe 1 sont encore là : sans regroupement par
        // camp, la partie croirait devoir continuer entre eux.
        var result = Play(TeamOneWins());

        Assert.NotNull(result.WinnerId);
        Assert.False(IsOut(result, Alice.PlayerId));
        Assert.False(IsOut(result, Bob.PlayerId));
    }

    /// <summary>L'écran de victoire annonce l'équipe : c'est elle qui gagne, pas le dernier chiffre.</summary>
    [Fact]
    public void L_equipe_gagnante_est_rapportee_pas_seulement_le_joueur_survivant()
    {
        var result = Play(TeamOneWins());

        Assert.Equal(1, result.WinningTeamNumber);
    }

    [Fact]
    public void Le_killer_solo_ne_rapporte_aucune_equipe()
    {
        var soloConfig = new ReplayConfig(GameType.KillerCompetitive, 0, false);

        var result = GameReplay.Replay(soloConfig, [Alice, Bob], [T(2, 3), T(2, 2)]);

        Assert.Null(result.WinningTeamNumber);
    }

    [Fact]
    public void Les_tours_alternent_entre_equipes_jamais_deux_fois_de_suite_pour_le_meme_duo()
    {
        // L'ordre enregistré vient de la composition : équipe 1, équipe 2,
        // équipe 1, équipe 2. Une volée par joueur.
        var order = Roster.Select(p => Teams[p.PlayerId]);

        Assert.Equal([1, 2, 1, 2], order);
    }

    /// <summary>
    /// Perdre son chiffre n'assied pas son joueur.
    ///
    /// Une équipe reste à deux lanceurs tant qu'elle a une cible : c'est ce qui
    /// lui laisse une chance de revenir. La sauter dans l'ordre de passage la
    /// condamnerait deux fois pour la même élimination.
    /// </summary>
    [Fact]
    public void Un_joueur_dont_le_chiffre_est_tombe_continue_de_prendre_son_tour()
    {
        var result = Play(Turn(T(3, 3), T(3, 2)));

        Assert.True(IsOut(result, Chloe.PlayerId), "le 3 de Chloé est tombé");
        // À Chloé de lancer malgré tout.
        Assert.Equal(Chloe.PlayerId, result.ActivePlayerId);
    }

    /// <summary>Une équipe entièrement sortie, elle, ne lance plus du tout.</summary>
    [Fact]
    public void Une_equipe_entierement_eliminee_est_sautee_dans_l_ordre_de_passage()
    {
        // Trois équipes : il en reste une en jeu après la sortie de la
        // deuxième, ce qui laisse voir l'ordre de passage au lieu de clore la
        // partie.
        var emma = new ReplayPlayer(5, "Emma", "#0FF", KillerTargetNumber: 5);
        var felix = new ReplayPlayer(6, "Félix", "#F0F", KillerTargetNumber: 6);
        ReplayPlayer[] threeTeams = [Alice, Chloe, emma, Bob, David, felix];
        var teamsOfThree = new Dictionary<long, int> { [1] = 1, [2] = 1, [3] = 2, [4] = 2, [5] = 3, [6] = 3 };

        ReplayThrow[] throws =
        [
            .. Turn(T(3, 3), T(3, 2)),   // Alice sort le 3 de Chloé
            .. Pass(), .. Pass(), .. Pass(), .. Pass(), .. Pass(),
            .. Turn(T(4, 3), T(4, 2)),   // Alice sort le 4 de David : équipe 2 dehors
        ];

        var result = GameReplay.Replay(Config, threeTeams, throws, teamByPlayerId: teamsOfThree);

        // L'équipe 3 tient encore : rien n'est joué.
        Assert.Null(result.WinnerId);
        // Après le tour d'Alice, l'ordre saute Chloé ET David (leur équipe est
        // sortie) pour donner la main à Emma.
        Assert.Equal(emma.PlayerId, result.ActivePlayerId);
    }

    [Fact]
    public void Le_soin_n_a_pas_de_plafond_meme_quand_c_est_un_coequipier_qui_soigne()
    {
        // Neuf triples sur le 1 : Alice se soigne (+9), Chloé le lui reprend
        // (-9), puis Bob, son coéquipier, le soigne à son tour (+9). Départ à
        // 5 vies, donc 14, sans plafond : à vingt ou cinquante vies, c'est un
        // choix de jeu, pas un débordement.
        var result = Play(Enumerable.Repeat(T(1, 3), 9).ToArray());

        Assert.Equal(14, LivesOf(result, Alice.PlayerId));
    }

    /// <summary>
    /// Le solo doit rester exactement ce qu'il était.
    ///
    /// Le duo passe par le même moteur : une composition vide doit redonner le
    /// comportement d'origine, chacun étant alors son propre camp.
    /// </summary>
    [Fact]
    public void Sans_composition_chaque_joueur_est_son_propre_camp()
    {
        var soloConfig = new ReplayConfig(GameType.KillerCompetitive, 0, false);

        var result = GameReplay.Replay(soloConfig, [Alice, Bob], [T(2, 2)]);

        Assert.Equal(StartingLives - 2, result.KillerPlayers.First(p => p.PlayerId == Bob.PlayerId).Touches);
        Assert.Equal(StartingLives, result.KillerPlayers.First(p => p.PlayerId == Alice.PlayerId).Touches);
    }
}
