using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Training;

namespace SambarreyDart.Domain.Tests.Training;

/// <summary>
/// Le déroulé d'une séance, exercice par exercice.
///
/// C'est ici que vivent les règles réellement appliquées pendant qu'on lance :
/// elles ne se voient nulle part ailleurs, et une erreur y produit une séance qui
/// se termine trop tôt, une moyenne fausse ou un exercice qui ne s'arrête jamais :
/// rien qui plante, tout qui trompe.
/// </summary>
public class DrillStateTests
{
    /// <summary>Une finition fixe : le tirage au sort n'a pas à rendre les tests instables.</summary>
    private static DrillState Drill(TrainingKind kind, int checkout = 40) => new(kind, () => checkout);

    private static void ThrowAll(DrillState state, int count, int baseValue, int multiplier = 1)
    {
        for (var dart = 0; dart < count; dart++) state.RegisterThrow(baseValue, multiplier);
    }

    private static string Stat(IReadOnlyList<DrillStat> stats, string label) =>
        stats.Single(stat => stat.Label == label).Value;

    // ------------------------------------------------------------ TEST DE NIVEAU

    [Fact]
    public void Le_test_de_niveau_enchaîne_ses_volées_de_marque_puis_ses_doubles()
    {
        var state = Drill(TrainingKind.SkillTest);

        // 10 volées de 3 fléchettes : 30 lancers de marque.
        ThrowAll(state, 30, 20);
        Assert.False(state.IsFinished, "le test ne doit pas finir avant les doubles");
        Assert.Equal("DOUBLES", state.TargetLabel);

        ThrowAll(state, 20, 10, multiplier: 2);
        Assert.True(state.IsFinished);
    }

    [Fact]
    public void Seules_les_volées_de_marque_comptent_dans_la_moyenne()
    {
        var state = Drill(TrainingKind.SkillTest);

        // 30 fléchettes à 20 points : 600 points, 60 de moyenne.
        ThrowAll(state, 30, 20);
        // Puis 20 doubles 1 (2 points) : s'ils comptaient, la moyenne s'effondrerait.
        ThrowAll(state, 20, 1, multiplier: 2);

        Assert.Equal(600, state.PointsScored);
        Assert.Equal(60.0, state.ThreeDartAverage, 3);
    }

    [Fact]
    public void Le_test_de_niveau_rend_les_doubles_touchés_sur_les_doubles_lancés()
    {
        var state = Drill(TrainingKind.SkillTest);
        ThrowAll(state, 30, 20);

        ThrowAll(state, 5, 10, multiplier: 2);   // 5 doubles touchés
        ThrowAll(state, 15, 10, multiplier: 1);  // 15 simples : ratés pour cet exercice

        Assert.Equal(5, state.Hits);
        Assert.Equal(20, state.Attempts);
    }

    /// <summary>
    /// La moyenne enregistrée doit être celle qui a été affichée.
    ///
    /// Le bilan de séance et la fiche du joueur calculent la moyenne à deux
    /// endroits différents : l'écran depuis <see cref="DrillState"/>, la base depuis le
    /// couple (points, fléchettes) qu'on lui a passé. Apparier les points de
    /// marque avec le total des fléchettes rendait 36 pour un test réalisé à
    /// 60, sans rien casser, juste un chiffre faux dans l'historique.
    /// </summary>
    [Fact]
    public void Les_fléchettes_enregistrées_à_côté_des_points_sont_celles_dont_viennent_les_points()
    {
        var state = Drill(TrainingKind.SkillTest);
        ThrowAll(state, 30, 20);
        ThrowAll(state, 20, 10, multiplier: 2);

        // Ce que l'écran enregistre, et ce que la base en recalculera.
        var recordedAverage = state.PointsScored * 3.0 / state.ScoringDarts;

        Assert.Equal(30, state.ScoringDarts);
        Assert.Equal(50, state.DartsThrown);
        Assert.Equal(state.ThreeDartAverage, recordedAverage, 3);
    }

    [Fact]
    public void Hors_du_test_de_niveau_chaque_fléchette_est_une_fléchette_de_marque()
    {
        var state = Drill(TrainingKind.Scoring20);
        ThrowAll(state, 12, 20);

        Assert.Equal(state.DartsThrown, state.ScoringDarts);
    }

    [Fact]
    public void Le_test_de_niveau_annonce_sa_phase_et_son_bilan()
    {
        var state = Drill(TrainingKind.SkillTest);

        Assert.Equal("20", state.TargetLabel);
        Assert.Equal("Marquez le plus possible. Volée 1 sur 10.", state.Instruction);
        Assert.Equal(0.0, state.Progress, 3);

        ThrowAll(state, 4, 20);
        Assert.Equal("Marquez le plus possible. Volée 2 sur 10.", state.Instruction);
        Assert.Equal(["20"], state.TurnDarts);
        Assert.Equal(2, state.DartsRemainingInTurn);

        ThrowAll(state, 26, 20);
        Assert.Equal("N'importe quel double. 20 fléchettes restantes.", state.Instruction);
        Assert.Equal(0.6, state.Progress, 3);

        ThrowAll(state, 5, 10, multiplier: 2);
        ThrowAll(state, 15, 10);

        Assert.Equal("60,0", Stat(state.LiveStats, "Moyenne / 3 fléchettes"));
        Assert.Equal("5 / 20", Stat(state.LiveStats, "Doubles touchés"));
        Assert.Equal("60,0", state.ResultHeadline);
        Assert.Equal("Niveau Confirmé · 25 % de doubles", state.ResultDetail);
        Assert.Equal(
            [
                new DrillStat("Fléchettes lancées", "50"),
                new DrillStat("Points marqués", "600"),
                new DrillStat("Moyenne / fléchette", "20,0"),
                new DrillStat("Doubles", "5 / 20"),
            ],
            state.SummaryStats);
        Assert.Equal(600, state.FinalScore);
        Assert.Equal(1.0, state.Progress, 3);
    }

    // ------------------------------------------------------- AUTOUR DE L'HORLOGE

    [Fact]
    public void L_horloge_avance_sur_n_importe_quel_multiplicateur_du_bon_chiffre()
    {
        var state = Drill(TrainingKind.AroundTheClock);

        Assert.Equal("1", state.TargetLabel);
        state.RegisterThrow(1, 3);  // triple 1 : la cible est touchée
        Assert.Equal("2", state.TargetLabel);
        state.RegisterThrow(2, 2);
        Assert.Equal("3", state.TargetLabel);
    }

    [Fact]
    public void Un_raté_à_l_horloge_coûte_une_fléchette_mais_jamais_la_cible()
    {
        var state = Drill(TrainingKind.AroundTheClock);

        ThrowAll(state, 5, 19);
        Assert.Equal("1", state.TargetLabel);
        Assert.Equal(5, state.DartsThrown);
    }

    [Fact]
    public void L_horloge_finit_après_le_bull_et_se_note_en_fléchettes()
    {
        var state = Drill(TrainingKind.AroundTheClock);

        for (var number = 1; number <= 20; number++) state.RegisterThrow(number, 1);
        Assert.False(state.IsFinished);
        Assert.Equal("BULL", state.TargetLabel);

        state.RegisterThrow(25, 1);
        Assert.True(state.IsFinished);
        // 21 cibles, une fléchette chacune : le minimum théorique.
        Assert.Equal(21, state.FinalScore);
    }

    [Fact]
    public void L_horloge_affiche_son_avancement_et_son_bilan()
    {
        var state = Drill(TrainingKind.AroundTheClock);

        Assert.Equal("Simple, double ou triple : il suffit de toucher le chiffre.", state.Instruction);
        Assert.Equal(21, state.Attempts);
        Assert.Empty(state.TurnDarts);
        Assert.Equal(3, state.DartsRemainingInTurn);

        state.RegisterThrow(5, 1);
        state.RegisterThrow(1, 1);
        state.RegisterThrow(7, 1);
        state.RegisterThrow(2, 2);

        Assert.Equal(2, state.Hits);
        Assert.Equal("2 / 21", Stat(state.LiveStats, "Cibles passées"));
        Assert.Equal("4", Stat(state.LiveStats, "Fléchettes"));
        Assert.Equal(2.0 / 21, state.Progress, 3);
        Assert.Equal("2,0 fl.", Stat(state.SummaryStats, "Moyenne par cible"));

        for (var number = 3; number <= 20; number++) state.RegisterThrow(number, 1);
        state.RegisterThrow(25, 2);

        Assert.True(state.IsFinished);
        Assert.Equal("\u2014", state.TargetLabel);
        Assert.Equal("23 fléchettes", state.ResultHeadline);
        Assert.Equal("Excellent", state.ResultDetail);
        Assert.Equal("21 / 21", Stat(state.SummaryStats, "Cibles passées"));
        Assert.Equal("1,1 fl.", Stat(state.SummaryStats, "Moyenne par cible"));

        // Une fois le tour bouclé, une fléchette de plus ne compte pas.
        state.RegisterThrow(20, 1);
        Assert.Equal(23, state.DartsThrown);
    }

    // ----------------------------------------------------------------- BOB'S 27

    [Fact]
    public void Bobs_part_de_vingt_sept_et_ajoute_le_double_une_fois_par_touche()
    {
        var state = Drill(TrainingKind.Bobs27);

        // Double 1 touché deux fois sur trois : 27 + 2 + 2 = 31.
        state.RegisterThrow(1, 2);
        state.RegisterThrow(1, 2);
        state.RegisterThrow(1, 1);

        Assert.Equal("31 pts", state.IsFinished ? state.ResultHeadline : "31 pts");
        Assert.Equal("D2", state.TargetLabel);
        // Le score en cours, lui, se lit directement.
        Assert.Equal("31", Stat(state.LiveStats, "Score"));
        Assert.Equal(31, state.FinalScore);
    }

    [Fact]
    public void Rater_les_trois_fléchettes_à_bobs_retire_la_valeur_du_double()
    {
        var state = Drill(TrainingKind.Bobs27);

        // Trois ratés sur le double 1 : 27 - 2 = 25, et on passe au double 2.
        ThrowAll(state, 3, 5);
        Assert.Equal("D2", state.TargetLabel);
        Assert.False(state.IsFinished);
        Assert.Equal(25, state.FinalScore);
    }

    [Fact]
    public void Bobs_arrête_la_séance_dès_que_le_score_tombe_à_zéro()
    {
        var state = Drill(TrainingKind.Bobs27);

        // Rater les doubles 1 à 6 coûte 2+4+6+8+10+12 = 42, bien plus que 27.
        for (var target = 0; target < 6; target++) ThrowAll(state, 3, 19);

        Assert.True(state.IsFinished, "le score doit tomber à zéro et arrêter la séance");
        // 27 - 2 - 4 - 6 - 8 = 7, puis - 10 : la séance s'arrête au double 5, à -3.
        Assert.Equal(15, state.DartsThrown);
        Assert.Equal("-3 pts", state.ResultHeadline);
        Assert.Equal("Tombé à zéro : la séance s'arrête là.", state.ResultDetail);
        Assert.Equal("5 / 21", Stat(state.SummaryStats, "Cibles jouées"));
    }

    [Fact]
    public void Seul_un_double_compte_à_bobs_un_simple_sur_le_chiffre_ne_compte_pas()
    {
        var state = Drill(TrainingKind.Bobs27);

        // Trois simples 1 : la cible est manquée, le score baisse.
        ThrowAll(state, 3, 1, multiplier: 1);
        Assert.Equal("D2", state.TargetLabel);
        Assert.Equal(0, state.Hits);
    }

    [Fact]
    public void Un_tour_complet_de_bobs_finit_sur_le_bull()
    {
        var state = Drill(TrainingKind.Bobs27);

        Assert.Equal("D1", state.TargetLabel);
        Assert.Equal("Le double uniquement. Rater les trois coûte 2 points.", state.Instruction);

        // Un double touché par cible : 27 + 2 x (1 + … + 20) + 50 = 497.
        for (var target = 1; target <= 20; target++)
        {
            state.RegisterThrow(target, 2);
            Assert.Equal(["D" + target], state.TurnDarts);
            Assert.Equal(2, state.DartsRemainingInTurn);
            state.RegisterMissedRest();
        }

        Assert.Equal("BULL", state.TargetLabel);
        Assert.Equal("Le double uniquement. Rater les trois coûte 50 points.", state.Instruction);
        Assert.Equal("21 / 21", Stat(state.LiveStats, "Cible"));
        Assert.False(state.IsFinished);

        state.RegisterThrow(25, 2);
        Assert.Equal(["BULL"], state.TurnDarts);
        state.RegisterThrow(0, 1);
        Assert.Equal(["BULL", "RATÉ"], state.TurnDarts);
        state.RegisterThrow(25, 1);

        Assert.True(state.IsFinished);
        Assert.Equal(497, state.FinalScore);
        Assert.Equal("497 pts", state.ResultHeadline);
        Assert.Equal("Tour complet.", state.ResultDetail);
        Assert.Equal(21, state.Hits);
        Assert.Equal(21, state.Attempts);
        Assert.Equal("\u2014", state.TargetLabel);
        Assert.Equal("Le double uniquement. Rater les trois coûte 0 points.", state.Instruction);
        Assert.Equal(1.0, state.Progress, 3);
        Assert.Equal("21", Stat(state.SummaryStats, "Doubles touchés"));
    }

    // --------------------------------------------------------------- FINITIONS

    [Fact]
    public void Une_finition_ne_compte_que_si_elle_se_termine_sur_un_double()
    {
        var state = Drill(TrainingKind.Checkout, checkout: 40);

        state.RegisterThrow(20, 2); // D20 = 40 pile : finition valide
        Assert.Equal(1, state.Hits);
    }

    [Fact]
    public void Finir_sur_un_simple_est_un_dépassement_pas_une_finition()
    {
        var state = Drill(TrainingKind.Checkout, checkout: 20);

        state.RegisterThrow(20, 1); // 20 pile mais pas sur un double
        Assert.Equal(0, state.Hits);
        Assert.Equal(1, state.Attempts);
    }

    [Fact]
    public void Dépasser_le_score_restant_met_fin_à_la_tentative()
    {
        var state = Drill(TrainingKind.Checkout, checkout: 40);

        state.RegisterThrow(20, 3); // 60 sur 40 : dépassement
        Assert.Equal(0, state.Hits);
        Assert.Equal(1, state.Attempts);
    }

    [Fact]
    public void L_exercice_de_finitions_s_arrête_après_ses_dix_tentatives()
    {
        var state = Drill(TrainingKind.Checkout, checkout: 40);

        for (var attempt = 0; attempt < DrillState.CheckoutRounds; attempt++) state.RegisterThrow(20, 3);

        Assert.True(state.IsFinished);
        Assert.Equal(DrillState.CheckoutRounds, state.Attempts);
    }

    [Fact]
    public void Une_finition_se_construit_sur_trois_fléchettes_et_s_épuise_à_la_troisième()
    {
        var state = Drill(TrainingKind.Checkout, checkout: 100);

        Assert.Equal("100", state.TargetLabel);
        Assert.Equal("À finir sur un double, en trois fléchettes.", state.Instruction);

        state.RegisterThrow(20, 3);
        Assert.Equal("40", state.TargetLabel);
        Assert.Equal(["T20"], state.TurnDarts);
        Assert.Equal(2, state.DartsRemainingInTurn);
        Assert.Equal(0, state.Attempts);

        state.RegisterThrow(20, 2); // T20 puis D20 : 100 fini en deux fléchettes
        Assert.Equal(1, state.Hits);
        Assert.Equal(1, state.Attempts);
        Assert.Equal("100", state.TargetLabel);
        Assert.Empty(state.TurnDarts);
        Assert.Equal(3, state.DartsRemainingInTurn);

        // Trois fléchettes sans finir : la tentative est perdue.
        state.RegisterThrow(20, 1);
        state.RegisterThrow(5, 1);
        state.RegisterThrow(1, 1);
        Assert.Equal(1, state.Hits);
        Assert.Equal(2, state.Attempts);
        Assert.Equal("100", state.TargetLabel);

        Assert.Equal("1 / 2", Stat(state.LiveStats, "Finitions réussies"));
        Assert.Equal("8", Stat(state.LiveStats, "Reste à faire"));
        Assert.Equal(0.2, state.Progress, 3);
        Assert.Equal("1 / 2", state.ResultHeadline);
        Assert.Equal("Finitions réussies sur 10 tentatives.", state.ResultDetail);
        Assert.Equal("1", Stat(state.SummaryStats, "Réussites"));
        Assert.Equal("50 %", Stat(state.SummaryStats, "Taux"));
        Assert.Equal(1, state.FinalScore);
    }

    [Fact]
    public void Chaque_tentative_tire_une_nouvelle_finition()
    {
        var targets = new Queue<int>([40, 32, 50]);
        var state = new DrillState(TrainingKind.Checkout, () => targets.Dequeue());

        Assert.Equal("40", state.TargetLabel);
        state.RegisterThrow(20, 2);
        Assert.Equal("32", state.TargetLabel);
        state.RegisterThrow(16, 2);
        Assert.Equal("50", state.TargetLabel);
        Assert.Equal(2, state.Hits);
    }

    [Fact]
    public void Le_bouton_raté_à_une_finition_épuise_la_tentative_en_cours()
    {
        var state = Drill(TrainingKind.Checkout, checkout: 100);

        state.RegisterThrow(20, 1);
        state.RegisterMissedRest();

        Assert.Equal(3, state.DartsThrown);
        Assert.Equal(1, state.Attempts);
        Assert.Equal(0, state.Hits);
        Assert.Equal("0 %", Stat(state.SummaryStats, "Taux"));
    }

    [Fact]
    public void Le_tirage_au_hasard_ne_propose_que_des_finitions_praticables()
    {
        var state = DrillState.CreateRandom(TrainingKind.Checkout, new Random(42));

        var guard = 0;
        while (!state.IsFinished && guard++ < 100)
        {
            // Au début d'une tentative, le score affiché est la finition tirée.
            if (state.TurnDarts.Count == 0)
            {
                Assert.Contains(int.Parse(state.TargetLabel), CheckoutDrill.Checkouts);
            }

            // Un triple ne finit jamais : la tentative se perd par dépassement ou à la troisième fléchette.
            state.RegisterThrow(20, 3);
        }

        Assert.True(state.IsFinished);
        Assert.Equal(DrillState.CheckoutRounds, state.Attempts);
        Assert.Equal(0, state.Hits);
    }

    // ------------------------------------------------------------------ ANNULER

    [Fact]
    public void Annuler_rembobine_l_exercice_pas_seulement_le_compte_des_fléchettes()
    {
        var state = Drill(TrainingKind.AroundTheClock);

        state.RegisterThrow(1, 1);
        state.RegisterThrow(2, 1);
        Assert.Equal("3", state.TargetLabel);

        state.Undo();

        // La cible doit revenir avec la fléchette : compter les fléchettes sans
        // rejouer les règles laissait la cible en avance.
        Assert.Equal("2", state.TargetLabel);
        Assert.Equal(1, state.DartsThrown);
    }

    [Fact]
    public void Annuler_garde_les_finitions_déjà_tirées_et_leur_résultat()
    {
        var targets = new Queue<int>([40, 32, 50, 60, 70, 80]);
        var state = new DrillState(TrainingKind.Checkout, () => targets.Dequeue());
        state.RegisterThrow(20, 2);
        state.RegisterThrow(16, 2);
        state.RegisterThrow(10, 1);

        state.Undo();

        Assert.Equal(2, state.Hits);
        Assert.Equal(2, state.Attempts);
        Assert.Equal("50", state.TargetLabel);

        // Rouvrir une tentative finie ne change pas non plus celle qui la suit.
        state.Undo();
        Assert.Equal("32", state.TargetLabel);
        state.RegisterThrow(16, 2);
        Assert.Equal("50", state.TargetLabel);
    }

    [Fact]
    public void Annuler_sur_une_séance_vide_ne_fait_rien()
    {
        var state = Drill(TrainingKind.Scoring20);

        state.Undo();

        Assert.Equal(0, state.DartsThrown);
    }

    [Fact]
    public void Annuler_rouvre_une_séance_de_bobs_tombée_à_zéro()
    {
        var state = Drill(TrainingKind.Bobs27);
        for (var target = 0; target < 5; target++) ThrowAll(state, 3, 19);
        Assert.True(state.IsFinished);

        state.Undo();

        Assert.False(state.IsFinished);
        Assert.Equal(14, state.DartsThrown);
        Assert.Equal("D5", state.TargetLabel);
        Assert.Equal(7, state.FinalScore);
    }

    [Fact]
    public void Remettre_à_zéro_efface_toute_la_séance()
    {
        var state = Drill(TrainingKind.Checkout, checkout: 40);
        state.RegisterThrow(20, 2);
        state.RegisterThrow(10, 1);

        state.Reset();

        Assert.Equal(0, state.DartsThrown);
        Assert.Equal(0, state.Hits);
        Assert.Equal(0, state.Attempts);
        Assert.Equal("40", state.TargetLabel);
        Assert.Empty(state.TurnDarts);
    }

    [Fact]
    public void Le_bouton_raté_complète_le_reste_de_la_volée()
    {
        var state = Drill(TrainingKind.Scoring20);

        state.RegisterThrow(20, 1);
        state.RegisterMissedRest();

        Assert.Equal(3, state.DartsThrown);
        Assert.Equal(20, state.PointsScored);
    }

    // ------------------------------------------------------- ENTRAÎNEMENT AU 20

    [Fact]
    public void L_entraînement_au_20_finit_après_ses_volées_prévues()
    {
        var state = Drill(TrainingKind.Scoring20);

        ThrowAll(state, DrillState.ScoringRounds * 3 - 1, 20);
        Assert.False(state.IsFinished);

        state.RegisterThrow(20, 1);
        Assert.True(state.IsFinished);
    }

    [Fact]
    public void Ne_lancer_que_des_triples_vingt_donne_la_moyenne_maximale()
    {
        var state = Drill(TrainingKind.Scoring20);

        ThrowAll(state, DrillState.ScoringRounds * 3, 20, multiplier: 3);

        Assert.Equal(180.0, state.ThreeDartAverage, 3);
    }

    [Fact]
    public void L_entraînement_au_20_compte_ses_vingt_et_ses_triples()
    {
        var state = Drill(TrainingKind.Scoring20);

        Assert.Equal("20", state.TargetLabel);
        Assert.Equal("Volée 1 sur 10. Visez toujours le même endroit.", state.Instruction);

        state.RegisterThrow(20, 3);
        state.RegisterThrow(20, 1);
        state.RegisterThrow(5, 2);
        state.RegisterThrow(25, 2);
        state.RegisterThrow(0, 1);

        Assert.Equal(["BULL", "RATÉ"], state.TurnDarts);
        Assert.Equal(1, state.DartsRemainingInTurn);
        Assert.Equal("Volée 2 sur 10. Visez toujours le même endroit.", state.Instruction);
        Assert.Equal(2, state.Hits);
        Assert.Equal(5, state.Attempts);
        Assert.Equal(140, state.PointsScored);
        Assert.Equal(140, state.FinalScore);
        Assert.Equal(5.0 / 30, state.Progress, 3);

        Assert.Equal(
            [
                new DrillStat("Moyenne / 3 fléchettes", "84,0"),
                new DrillStat("Points", "140"),
                new DrillStat("20 touchés", "2 / 5"),
            ],
            state.LiveStats);
        Assert.Equal("84,0", state.ResultHeadline);
        Assert.Equal("Niveau Avancé", state.ResultDetail);
        Assert.Equal(
            [
                new DrillStat("Fléchettes lancées", "5"),
                new DrillStat("Points marqués", "140"),
                new DrillStat("20 touchés", "2 / 5"),
                new DrillStat("Triples 20", "1"),
            ],
            state.SummaryStats);
    }

    [Fact]
    public void Une_séance_terminée_n_accepte_plus_de_fléchette()
    {
        var state = Drill(TrainingKind.Scoring20);
        ThrowAll(state, 30, 20);

        state.RegisterThrow(20, 3);

        Assert.Equal(30, state.DartsThrown);
        Assert.Equal(600, state.PointsScored);
    }
}
