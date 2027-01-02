using SambarreyDart.Domain.Training;

namespace SambarreyDart.Domain.Tests.Training;

/// <summary>
/// Le test de niveau et son barème.
///
/// Les seuils sont l'échelle employée dans le monde des fléchettes, pas des
/// chiffres de confort : les figer ici évite qu'ils dérivent au fil des
/// retouches et qu'un joueur change de palier sans avoir changé de jeu.
/// </summary>
public class TrainingSkillTests
{
    [Fact]
    public void C_est_la_moyenne_à_trois_fléchettes_qui_situe_un_joueur_pas_celle_par_fléchette()
    {
        // 30 fléchettes, 450 points : 15 par fléchette, donc 45 de moyenne.
        var result = new SkillTestResult(
            ScoringDarts: 30,
            ScoringPoints: 450,
            DoubleAttempts: 20,
            DoubleHits: 4);

        Assert.Equal(15.0, result.PointsPerDart, 3);
        Assert.Equal(45.0, result.ThreeDartAverage, 3);
        Assert.Equal(SkillLevel.Amateur, result.Level);
        Assert.Equal(20.0, result.DoubleRatio, 3);
    }

    [Fact]
    public void Chaque_palier_commence_pile_sur_son_seuil()
    {
        // Pile sur le seuil : le palier est atteint, pas « presque ».
        Assert.Equal(SkillLevel.Amateur, SkillLevels.Of(30.0));
        Assert.Equal(SkillLevel.Club, SkillLevels.Of(46.0));
        Assert.Equal(SkillLevel.County, SkillLevels.Of(56.0));
        Assert.Equal(SkillLevel.Elite, SkillLevels.Of(71.0));
        Assert.Equal(SkillLevel.Pro, SkillLevels.Of(86.0));
    }

    [Fact]
    public void Juste_sous_un_seuil_on_reste_au_palier_du_dessous()
    {
        Assert.Equal(SkillLevel.Beginner, SkillLevels.Of(29.9));
        Assert.Equal(SkillLevel.Amateur, SkillLevels.Of(45.9));
        Assert.Equal(SkillLevel.Elite, SkillLevels.Of(85.9));
    }

    [Fact]
    public void Une_moyenne_de_débutant_tombe_au_palier_le_plus_bas_pas_en_dessous()
    {
        Assert.Equal(SkillLevel.Beginner, SkillLevels.Of(0.0));
    }

    [Fact]
    public void Le_palier_le_plus_haut_n_a_pas_de_suivant()
    {
        Assert.Equal(SkillLevel.Amateur, SkillLevels.Next(SkillLevel.Beginner));
        Assert.Equal(SkillLevel.Pro, SkillLevels.Next(SkillLevel.Elite));
        Assert.Null(SkillLevels.Next(SkillLevel.Pro));
    }

    [Fact]
    public void Bien_marquer_mais_rater_les_doubles_désigne_les_doubles()
    {
        // 60 de moyenne (bonne marque), 1 double sur 20 (5 %).
        var result = new SkillTestResult(
            ScoringDarts: 30,
            ScoringPoints: 600,
            DoubleAttempts: 20,
            DoubleHits: 1);

        Assert.Equal(TrainingFocus.Doubles, result.Advice);
    }

    [Fact]
    public void Bien_finir_mais_marquer_lentement_désigne_la_marque()
    {
        // 30 de moyenne (marque faible), 8 doubles sur 20 (40 %).
        var result = new SkillTestResult(
            ScoringDarts: 30,
            ScoringPoints: 300,
            DoubleAttempts: 20,
            DoubleHits: 8);

        Assert.Equal(TrainingFocus.Scoring, result.Advice);
    }

    [Fact]
    public void Un_test_vide_ne_conseille_rien_de_particulier_plutôt_que_de_diviser_par_zéro()
    {
        var result = new SkillTestResult(0, 0, 0, 0);

        Assert.Equal(0.0, result.ThreeDartAverage, 3);
        Assert.Equal(0.0, result.DoubleRatio, 3);
        Assert.Equal(TrainingFocus.Balanced, result.Advice);
        Assert.Equal(SkillLevel.Beginner, result.Level);
    }

    [Theory]
    // Marque et doubles tous deux solides, ou tous deux faibles : rien ne ressort.
    [InlineData(600, 8, TrainingFocus.Balanced)]
    [InlineData(300, 1, TrainingFocus.Balanced)]
    // Pile sur les seuils (45 de moyenne, 15 % de doubles) : la marque suit, les doubles aussi.
    [InlineData(450, 3, TrainingFocus.Balanced)]
    [InlineData(450, 2, TrainingFocus.Doubles)]
    [InlineData(449, 3, TrainingFocus.Scoring)]
    public void Le_conseil_compare_les_deux_mesures_entre_elles(int scoringPoints, int doubleHits, TrainingFocus expected)
    {
        var result = new SkillTestResult(ScoringDarts: 30, ScoringPoints: scoringPoints, DoubleAttempts: 20, DoubleHits: doubleHits);

        Assert.Equal(expected, result.Advice);
    }

    [Fact]
    public void Les_paliers_gardent_leurs_seuils_et_leurs_libellés()
    {
        Assert.Equal(
            [SkillLevel.Beginner, SkillLevel.Amateur, SkillLevel.Club, SkillLevel.County, SkillLevel.Elite, SkillLevel.Pro],
            SkillLevels.All);
        Assert.Equal([0.0, 30.0, 46.0, 56.0, 71.0, 86.0], SkillLevels.All.Select(level => level.MinAverage()));
        Assert.Equal(
            ["Débutant", "Amateur", "Joueur de club", "Confirmé", "Avancé", "Professionnel"],
            SkillLevels.All.Select(level => level.Label()));
        Assert.All(SkillLevels.All, level => Assert.False(string.IsNullOrWhiteSpace(level.Description())));
        Assert.Equal("Niveau tournoi professionnel.", SkillLevel.Pro.Description());
    }

    [Fact]
    public void Une_moyenne_négative_n_atteint_aucun_palier()
    {
        Assert.Throws<InvalidOperationException>(() => SkillLevels.Of(-1.0));
    }

    [Fact]
    public void Chaque_conseil_a_son_titre_et_son_texte()
    {
        Assert.Equal("Travailler la marque", TrainingFocus.Scoring.Label());
        Assert.Equal("Travailler les doubles", TrainingFocus.Doubles.Label());
        Assert.Equal("Tout travailler", TrainingFocus.Balanced.Label());
        Assert.StartsWith("Vos doubles suivent", TrainingFocus.Scoring.Advice());
        Assert.Contains("Bob's 27 est fait pour ça", TrainingFocus.Doubles.Advice());
        Assert.EndsWith("sans laisser un côté derrière.", TrainingFocus.Balanced.Advice());
    }
}
