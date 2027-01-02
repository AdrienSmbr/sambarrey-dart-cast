using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

public class MatchAnalysisTests
{
    private static ReplayPlayer Player(long id, int target = 0) =>
        new(id, $"J{id}", "#FFFFFF", KillerTargetNumber: target);

    /// <summary>Fléchettes d'une volée complète, numérotées comme le fait l'écran de partie.</summary>
    private static ThrowEntity[] Turn(long playerId, int turnIndex, (int Base, int Multiplier)[] darts, bool isBust = false) =>
        darts.Select((dart, i) => new ThrowEntity
        {
            Id = playerId * 1000 + turnIndex * 10 + i,
            MatchId = 1,
            PlayerId = playerId,
            TurnIndex = turnIndex,
            DartIndex = i + 1,
            BaseValue = dart.Base,
            Multiplier = dart.Multiplier,
            IsBust = isBust,
        }).ToArray();

    [Fact]
    public void Les_moyennes_x01_ignorent_les_points_des_volees_bustees_mais_pas_les_flechettes_lancees()
    {
        ThrowEntity[] throws =
        [
            .. Turn(1, 0, [(20, 3), (20, 1), (0, 1)]),
            .. Turn(1, 1, [(20, 1), (20, 1), (20, 1)], isBust: true),
        ];

        var stats = Assert.Single(
            MatchAnalysis.Analyse(GameType.X01_501, 501, winnerId: null, [Player(1)], throws).PlayerStats);

        Assert.Equal(6, stats.TotalDarts);
        // Seule la première volée compte : 60 + 20 + 0.
        Assert.Equal(80, stats.TotalScore);
        Assert.Equal(80f / 6f, stats.Ppd, 0.001f);
        Assert.Equal(80f / 6f * 3f, stats.Ppr, 0.001f);
        Assert.Equal(80, stats.BestTurnScore);
        Assert.Equal(3, stats.Busts);
        Assert.Equal(1, stats.Triples);
    }

    [Fact]
    public void Les_triples_touches_dans_une_volee_bustee_restent_des_triples()
    {
        ThrowEntity[] throws =
        [
            .. Turn(1, 0, [(20, 1), (5, 1), (1, 1)]),
            .. Turn(1, 1, [(20, 3), (20, 3), (20, 2)], isBust: true),
        ];

        var stats = Assert.Single(
            MatchAnalysis.Analyse(GameType.X01_501, 501, winnerId: null, [Player(1)], throws).PlayerStats);

        // La volée est perdue, donc elle ne rapporte aucun point…
        Assert.Equal(26, stats.TotalScore);
        // …mais les fléchettes ont bien touché : deux triples et un double.
        // Même règle que les statistiques des fiches joueur, pour que la partie
        // et la fiche du joueur annoncent le même nombre.
        Assert.Equal(2, stats.Triples);
        Assert.Equal(1, stats.Doubles);
    }

    [Fact]
    public void La_timeline_x01_retire_les_scores_de_volee_et_laisse_intacte_une_volee_bustee()
    {
        ThrowEntity[] throws =
        [
            .. Turn(1, 0, [(20, 3), (20, 3), (20, 3)]),
            .. Turn(1, 1, [(20, 1), (20, 1), (20, 1)], isBust: true),
            .. Turn(1, 2, [(20, 1), (1, 1), (0, 1)]),
        ];

        var turns = MatchAnalysis.Analyse(GameType.X01_501, 501, winnerId: null, [Player(1)], throws).Turns;

        Assert.Equal([321, 321, 300], turns.Select(t => t.RemainingScoreAfter));
        Assert.True(turns[1].HasBust);
        Assert.Equal(0, turns[1].TurnScore);
    }

    [Fact]
    public void Le_libelle_de_sortie_n_est_donne_qu_au_vainqueur_du_x01()
    {
        ThrowEntity[] throws = [.. Turn(1, 0, [(20, 3), (16, 2)]), .. Turn(2, 0, [(19, 3)])];

        var stats = MatchAnalysis.Analyse(GameType.X01_301, 301, winnerId: 1, [Player(1), Player(2)], throws)
            .PlayerStats;

        // Le vainqueur passe en tête, avec sa dernière fléchette formatée.
        Assert.Equal(1L, stats[0].PlayerId);
        Assert.Equal("D16", stats[0].CheckoutDart);
        Assert.Null(stats[^1].CheckoutDart);
    }

    [Fact]
    public void La_finition_est_la_derniere_flechette_de_la_partie_pas_la_troisieme_d_une_volee_passee()
    {
        ThrowEntity[] throws = [.. Turn(1, 1, [(20, 3), (20, 3), (5, 1)]), .. Turn(1, 2, [(20, 1), (8, 2)])];

        var stats = Assert.Single(
            MatchAnalysis.Analyse(GameType.X01_301, 301, winnerId: 1, [Player(1)], throws).PlayerStats);

        Assert.Equal("D8", stats.CheckoutDart);
    }

    [Fact]
    public void Le_killer_ne_compte_que_les_flechettes_tombees_sur_un_chiffre_attribue()
    {
        var throws = Turn(1, 0, [(7, 1), (12, 1), (3, 1)]);

        var stats = Assert.Single(
            MatchAnalysis.Analyse(
                GameType.Killer, 0, winnerId: null, [Player(1, target: 7), Player(2, target: 12)], throws)
            .PlayerStats);

        // 7 et 12 sont attribués, 3 ne l'est pas.
        Assert.Equal(2, stats.UsefulHits);
        Assert.Equal(0, stats.EmptyTurns);
        Assert.Null(stats.CheckoutDart);
    }

    [Fact]
    public void Une_volee_complete_sans_une_seule_flechette_utile_compte_comme_vide()
    {
        ThrowEntity[] throws =
        [
            .. Turn(1, 0, [(3, 1), (4, 1), (5, 1)]),
            .. Turn(1, 1, [(20, 1), (3, 1), (4, 1)]),
        ];

        var stats = Assert.Single(
            MatchAnalysis.Analyse(GameType.Cricket, 0, winnerId: null, [Player(1)], throws).PlayerStats);

        Assert.Equal(1, stats.EmptyTurns);
        Assert.Equal(1, stats.UsefulHits);
    }

    [Fact]
    public void Une_partie_sans_aucun_lancer_s_analyse_en_rien_plutot_que_de_planter()
    {
        var analysis = MatchAnalysis.Analyse(GameType.X01_501, 501, winnerId: null, [Player(1)], []);

        Assert.Empty(analysis.PlayerStats);
        Assert.Empty(analysis.Turns);
    }

    // ------------------------------------------------- Compléments (absents du Kotlin)

    [Fact]
    public void Un_joueur_absent_de_la_liste_garde_un_nom_et_une_couleur_par_defaut()
    {
        var throws = Turn(9, 0, [(20, 1), (0, 1), (5, 1)]);

        var analysis = MatchAnalysis.Analyse(GameType.X01_501, 501, winnerId: null, [Player(1)], throws);

        var stats = Assert.Single(analysis.PlayerStats);
        Assert.Equal("Joueur", stats.Name);
        Assert.Equal("#FF6200EE", stats.AvatarColorHex);
        Assert.Equal(1, stats.Zeros);
        Assert.Equal(100f / 3f, stats.ZeroRatio, 0.001f);

        var turn = Assert.Single(analysis.Turns);
        Assert.Equal("Joueur", turn.PlayerName);
        Assert.Equal(476, turn.RemainingScoreAfter);
    }

    [Theory]
    [InlineData(25, 2, "BULL (50)")]
    [InlineData(25, 1, "25")]
    [InlineData(8, 2, "D8")]
    [InlineData(20, 3, "T20")]
    [InlineData(7, 1, "7")]
    public void Le_libelle_de_sortie_decrit_la_derniere_flechette(int baseValue, int multiplier, string expected)
    {
        var throws = Turn(1, 0, [(1, 1), (baseValue, multiplier)]);

        var stats = Assert.Single(
            MatchAnalysis.Analyse(GameType.X01_301, 301, winnerId: 1, [Player(1)], throws).PlayerStats);

        Assert.Equal(expected, stats.CheckoutDart);
    }

    [Fact]
    public void La_timeline_suit_l_ordre_reel_des_lancers_et_n_a_pas_de_score_restant_hors_x01()
    {
        // Les lancers arrivent dans le désordre de la base : ce sont turnIndex puis dartIndex qui font foi.
        ThrowEntity[] throws =
        [
            .. Turn(2, 1, [(20, 1), (19, 1), (18, 1)]),
            .. Turn(1, 0, [(20, 3), (0, 1), (0, 1)]),
        ];

        var turns = MatchAnalysis.Analyse(GameType.Cricket, 0, winnerId: null, [Player(1), Player(2)], throws).Turns;

        Assert.Equal([1L, 2L], turns.Select(t => t.PlayerId));
        Assert.Equal([60, 57], turns.Select(t => t.TurnScore));
        Assert.All(turns, t => Assert.Null(t.RemainingScoreAfter));
        Assert.Equal(3, turns[0].Darts.Count);
    }

    [Fact]
    public void Deux_analyses_du_meme_journal_sont_egales()
    {
        ThrowEntity[] throws =
        [
            .. Turn(1, 0, [(20, 3), (20, 1), (0, 1)]),
            .. Turn(2, 0, [(19, 1), (19, 1), (19, 1)]),
        ];
        ReplayPlayer[] players = [Player(1), Player(2)];

        var first = MatchAnalysis.Analyse(GameType.X01_501, 501, winnerId: null, players, throws);
        var second = MatchAnalysis.Analyse(GameType.X01_501, 501, winnerId: null, players, throws);

        Assert.True(first.Equals(second));
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }
}
