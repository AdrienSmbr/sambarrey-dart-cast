using SambarreyDart.Domain.Olympiad;

namespace SambarreyDart.Domain.Tests.Olympiad;

public class OlympiadFormatTests
{
    [Theory]
    [InlineData(21.0, "21")]
    [InlineData(0.0, "0")]
    [InlineData(2.5, "2,5")]
    [InlineData(0.5, "0,5")]
    // Arrondi au demi supérieur, comme l'app Android : 13,25 donne 13,3 et non 13,2.
    [InlineData(13.25, "13,3")]
    [InlineData(0.25, "0,3")]
    [InlineData(0.04, "0,0")]
    [InlineData(-0.25, "-0,3")]
    [InlineData(-3.0, "-3")]
    public void Un_score_entier_reste_entier_un_demi_point_garde_sa_virgule(double value, string expected)
    {
        Assert.Equal(expected, OlympiadFormat.FormatScore(value));
    }

    [Fact]
    public void La_couleur_proposée_tourne_dans_la_palette()
    {
        Assert.Equal("#FF2196F3", OlympiadFormat.DefaultTeamColor(0));
        Assert.Equal("#FFE53935", OlympiadFormat.DefaultTeamColor(1));
        Assert.Equal("#FF00ACC1", OlympiadFormat.DefaultTeamColor(5));
        // Sept équipes : la septième reprend la première couleur.
        Assert.Equal("#FF2196F3", OlympiadFormat.DefaultTeamColor(6));
    }
}
