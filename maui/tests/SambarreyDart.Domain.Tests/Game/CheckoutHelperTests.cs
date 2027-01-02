using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

public class CheckoutHelperTests
{
    private static readonly int[] SampleScores = [170, 121, 96, 64, 32];

    /// <summary>Total des points d'une suggestion telle que « T20 T20 Bull ».</summary>
    private static int TotalOf(string checkout) => checkout.Split(' ').Sum(token => token switch
    {
        "Bull" => 50,
        "25" => 25,
        _ when token[0] == 'T' => int.Parse(token[1..]) * 3,
        _ when token[0] == 'D' => int.Parse(token[1..]) * 2,
        _ => int.Parse(token),
    });

    /// <summary>La première suggestion, ou null si le score ne se finit pas.</summary>
    private static string? Checkout(int score, int dartsRemaining = 3, bool doubleOut = true) =>
        CheckoutHelper.GetCheckoutOptions(score, dartsRemaining, doubleOut, maxOptions: 1).FirstOrDefault();

    [Fact]
    public void Finit_sur_un_double_avec_une_seule_flechette()
    {
        Assert.Equal("D20", Checkout(40, dartsRemaining: 1));
        Assert.Equal("Bull", Checkout(50, dartsRemaining: 1));
    }

    [Fact]
    public void Un_score_impair_ne_se_finit_pas_en_une_flechette_en_double_out()
    {
        Assert.Null(Checkout(39, dartsRemaining: 1));
    }

    [Fact]
    public void Le_simple_out_permet_de_finir_sur_n_importe_quel_segment()
    {
        Assert.NotNull(Checkout(39, dartsRemaining: 1, doubleOut: false));
    }

    [Fact]
    public void Tous_les_scores_jusqu_au_maximum_sont_atteignables_en_trois_flechettes()
    {
        var unreachable = Enumerable.Range(2, CheckoutHelper.MaxCheckout - 1)
            .Where(score => Checkout(score, dartsRemaining: 3) is null);

        // 159, 162, 163, 165, 166, 168 et 169 n'ont pas de sortie en 3 fléchettes.
        Assert.Equal([159, 162, 163, 165, 166, 168, 169], unreachable);
    }

    [Fact]
    public void La_combinaison_suggeree_fait_bien_le_total_du_score()
    {
        foreach (var score in SampleScores)
        {
            var checkout = Checkout(score, dartsRemaining: 3);

            Assert.True(checkout is not null, $"pas de sortie trouvée pour {score}");
            Assert.True(score == TotalOf(checkout), $"mauvais total pour {score} ({checkout})");
        }
    }

    [Fact]
    public void Les_scores_hors_bornes_n_ont_pas_de_sortie()
    {
        Assert.Null(Checkout(171));
        Assert.Null(Checkout(1));
    }

    [Fact]
    public void Plusieurs_sorties_sont_proposees_pour_un_score_a_plusieurs_routes()
    {
        var options = CheckoutHelper.GetCheckoutOptions(100, dartsRemaining: 3);

        Assert.Equal(3, options.Count);
        // Pas de doublon : chaque option doit être une combinaison distincte.
        Assert.Equal(options.Count, options.Distinct().Count());
        // La première option reste la même que l'ancienne suggestion unique,
        // pour ne pas changer le choix par défaut déjà affiché ailleurs.
        Assert.Equal(Checkout(100, dartsRemaining: 3), options[0]);
    }

    [Fact]
    public void Les_sorties_proposees_respectent_le_maximum_demande()
    {
        var options = CheckoutHelper.GetCheckoutOptions(100, dartsRemaining: 3, maxOptions: 1);

        Assert.Single(options);
    }

    [Fact]
    public void Une_seule_flechette_restante_ne_donne_jamais_plus_d_une_sortie()
    {
        Assert.Equal(["D20"], CheckoutHelper.GetCheckoutOptions(40, dartsRemaining: 1));
        Assert.Empty(CheckoutHelper.GetCheckoutOptions(39, dartsRemaining: 1));
    }

    [Fact]
    public void Les_scores_inatteignables_ou_hors_bornes_ne_donnent_aucune_sortie()
    {
        Assert.Empty(CheckoutHelper.GetCheckoutOptions(169, dartsRemaining: 3));
        Assert.Empty(CheckoutHelper.GetCheckoutOptions(171));
        Assert.Empty(CheckoutHelper.GetCheckoutOptions(1));
    }

    [Fact]
    public void Chaque_sortie_proposee_fait_bien_le_total_du_score()
    {
        foreach (var score in SampleScores)
        {
            var options = CheckoutHelper.GetCheckoutOptions(score, dartsRemaining: 3);

            Assert.NotEmpty(options);
            foreach (var option in options)
            {
                Assert.True(score == TotalOf(option), $"mauvais total pour {score} ({option})");
            }
        }
    }

    // ------------------------------------------------- Compléments (absents du Kotlin)

    [Theory]
    [InlineData(170, 3, "T20 T20 Bull")]
    [InlineData(167, 3, "T20 T19 Bull")]
    [InlineData(100, 3, "T20 D20")]
    [InlineData(100, 2, "T20 D20")]
    [InlineData(32, 3, "D16")]
    [InlineData(3, 3, "1 D1")]
    [InlineData(2, 1, "D1")]
    public void Les_sorties_de_reference_en_double_out(int score, int darts, string expected)
    {
        Assert.Equal(expected, Checkout(score, darts));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(-1)]
    public void Un_nombre_de_flechettes_hors_de_un_a_trois_ne_donne_rien(int darts)
    {
        Assert.Null(Checkout(40, darts));
        Assert.Empty(CheckoutHelper.GetCheckoutOptions(40, darts));
    }

    [Fact]
    public void Le_simple_out_finit_sur_le_triple_quand_il_tombe_juste()
    {
        Assert.Equal("T13", Checkout(39, dartsRemaining: 1, doubleOut: false));
        Assert.Equal("25", Checkout(25, dartsRemaining: 1, doubleOut: false));
    }

    [Fact]
    public void Chaque_score_finissable_donne_des_sorties_coherentes_avec_la_suggestion_unique()
    {
        for (var score = 2; score <= CheckoutHelper.MaxCheckout; score++)
        {
            for (var darts = 1; darts <= 3; darts++)
            {
                var single = Checkout(score, darts);
                var options = CheckoutHelper.GetCheckoutOptions(score, darts);

                if (single is null)
                {
                    Assert.Empty(options);
                    continue;
                }

                Assert.Equal(single, options[0]);
                Assert.True(options.Count <= 3);
                Assert.All(options, option =>
                {
                    Assert.Equal(score, TotalOf(option));
                    Assert.True(option.Split(' ').Length <= darts);
                });
            }
        }
    }
}
