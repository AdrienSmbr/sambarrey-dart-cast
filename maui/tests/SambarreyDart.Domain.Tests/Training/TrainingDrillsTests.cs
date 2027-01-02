using SambarreyDart.Domain.Training;

namespace SambarreyDart.Domain.Tests.Training;

/// <summary>
/// Les règles des exercices d'entraînement.
///
/// Bob's 27 a une règle contre-intuitive, rater coûte des points, et c'est
/// elle qui fait tout l'exercice. Se tromper de signe ne planterait rien : le
/// score monterait doucement au lieu de mettre sous pression, et le jeu perdrait
/// son intérêt sans que ça se voie.
/// </summary>
public class TrainingDrillsTests
{
    [Fact]
    public void Une_touche_ajoute_la_valeur_du_double_une_fois_par_fléchette()
    {
        // Double 6 touché deux fois : 27 + 12 + 12.
        Assert.Equal(51, Bobs27.ScoreAfter(score: 27, target: 6, hits: 2));
    }

    [Fact]
    public void Rater_les_trois_fléchettes_retire_la_valeur_du_double()
    {
        // Toute la difficulté du jeu tient dans ce signe.
        Assert.Equal(15, Bobs27.ScoreAfter(score: 27, target: 6, hits: 0));
    }

    [Fact]
    public void Un_raté_coûte_plus_cher_à_mesure_que_les_cibles_grossissent()
    {
        // Rater le double 1 coûte 2 points, rater le double 20 en coûte 40 :
        // c'est ce qui fait monter la pression au fil du tour.
        Assert.Equal(2, Bobs27.PointsFor(1));
        Assert.Equal(40, Bobs27.PointsFor(20));
        Assert.Equal(50, Bobs27.PointsFor(Bobs27.BullTarget));
    }

    [Fact]
    public void Atteindre_zéro_arrête_la_partie_et_passer_en_dessous_aussi()
    {
        Assert.True(Bobs27.IsBust(0));
        Assert.True(Bobs27.IsBust(-13));
        Assert.False(Bobs27.IsBust(1));
    }

    [Fact]
    public void Le_tour_va_du_double_un_au_bull()
    {
        Assert.Equal(21, Bobs27.Targets.Count);
        Assert.Equal(1, Bobs27.Targets[0]);
        Assert.Equal(Bobs27.BullTarget, Bobs27.Targets[^1]);
        Assert.Equal(27, Bobs27.StartingScore);
    }

    [Fact]
    public void Autour_de_l_horloge_couvre_tous_les_chiffres_puis_le_bull()
    {
        Assert.Equal(21, AroundTheClock.TargetCount);
        Assert.Equal(1, AroundTheClock.Targets[0]);
        Assert.Equal(AroundTheClock.BullTarget, AroundTheClock.Targets[^1]);
        Assert.Equal(Enumerable.Range(1, 20).Append(25), AroundTheClock.Targets);
    }

    [Fact]
    public void Moins_de_fléchettes_fait_un_meilleur_tour()
    {
        Assert.Equal("Excellent", AroundTheClock.Rating(35));
        Assert.Equal("Bon", AroundTheClock.Rating(80));
        Assert.Equal("À retravailler", AroundTheClock.Rating(200));
    }

    [Theory]
    [InlineData(21, "Excellent")]
    [InlineData(40, "Excellent")]
    [InlineData(41, "Très bon")]
    [InlineData(60, "Très bon")]
    [InlineData(61, "Bon")]
    [InlineData(90, "Bon")]
    [InlineData(91, "Correct")]
    [InlineData(130, "Correct")]
    [InlineData(131, "À retravailler")]
    public void Chaque_palier_d_appréciation_commence_pile_sur_son_seuil(int darts, string expected)
    {
        Assert.Equal(expected, AroundTheClock.Rating(darts));
    }

    [Fact]
    public void Les_finitions_sans_solution_en_trois_fléchettes_ne_sont_jamais_proposées()
    {
        // Ces scores n'ont aucune finition possible : les proposer ferait échouer
        // le joueur sur une cible qui n'existe pas.
        foreach (var impossible in new[] { 169, 168, 166, 165, 163, 162, 159 })
        {
            Assert.DoesNotContain(impossible, CheckoutDrill.Checkouts);
        }
    }

    [Fact]
    public void La_plage_des_finitions_s_arrête_à_la_plus_haute_finition_réelle()
    {
        Assert.Equal(41, CheckoutDrill.Checkouts[0]);
        Assert.Equal(170, CheckoutDrill.Checkouts[^1]);
        Assert.Equal(CheckoutDrill.MinCheckout, CheckoutDrill.Checkouts[0]);
        Assert.Equal(CheckoutDrill.MaxCheckout, CheckoutDrill.Checkouts[^1]);
        // 130 scores de 41 à 170, moins les sept impossibles.
        Assert.Equal(123, CheckoutDrill.Checkouts.Count);
    }
}
