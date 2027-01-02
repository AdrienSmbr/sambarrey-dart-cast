using System.Text.RegularExpressions;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

public class TeamPaletteTests
{
    [Fact]
    public void Les_quatre_premieres_equipes_gardent_leurs_couleurs_historiques()
    {
        Assert.Equal("#FF1E88E5", TeamPalette.ColorOf(1)); // bleu
        Assert.Equal("#FFE53935", TeamPalette.ColorOf(2)); // rouge
        Assert.Equal("#FF43A047", TeamPalette.ColorOf(3)); // vert
        Assert.Equal("#FFFB8C00", TeamPalette.ColorOf(4)); // orange
    }

    [Fact]
    public void Quinze_equipes_ont_quinze_couleurs_distinctes_au_format_des_avatars()
    {
        var colors = Enumerable.Range(1, 15).Select(TeamPalette.ColorOf).ToArray();

        Assert.Equal(15, colors.Distinct().Count());
        Assert.All(colors, color => Assert.Matches(new Regex("^#FF[0-9A-F]{6}$"), color));
        Assert.Equal("#FF757575", colors[^1]); // gris
    }

    [Fact]
    public void La_palette_boucle_au_dela_de_quinze_equipes()
    {
        Assert.Equal(TeamPalette.ColorOf(1), TeamPalette.ColorOf(16));
        Assert.Equal(TeamPalette.ColorOf(2), TeamPalette.ColorOf(17));
        Assert.Equal(TeamPalette.ColorOf(15), TeamPalette.ColorOf(30));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Un_numero_d_equipe_nul_ou_negatif_retombe_sur_la_premiere_couleur(int teamNumber)
    {
        Assert.Equal(TeamPalette.ColorOf(1), TeamPalette.ColorOf(teamNumber));
    }

    [Fact]
    public void Le_nom_d_une_equipe_porte_son_numero()
    {
        Assert.Equal("Équipe 1", TeamPalette.LabelOf(1));
        Assert.Equal("Équipe 12", TeamPalette.LabelOf(12));
    }
}
