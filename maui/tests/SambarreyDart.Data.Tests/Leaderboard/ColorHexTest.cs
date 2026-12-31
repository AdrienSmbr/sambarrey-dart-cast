using SambarreyDart.Domain.Common;

namespace SambarreyDart.Data.Tests.Leaderboard;

/// <summary>La conversion de couleur partagée par la télé et la page web du classement.</summary>
public class ColorHexTest
{
    [Fact]
    public void Le_format_Android_AARRGGBB_perd_son_opacite()
    {
        Assert.Equal("#6200EE", ColorHex.WebColor("#FF6200EE"));
        Assert.Equal("#EC407A", ColorHex.WebColor("#FFEC407A"));
    }

    [Fact]
    public void Une_couleur_deja_au_format_web_passe_telle_quelle()
    {
        Assert.Equal("#7E57C2", ColorHex.WebColor("#7E57C2"));
        Assert.Equal("#7E57C2", ColorHex.WebColor("7E57C2"));
    }

    [Fact]
    public void Une_couleur_illisible_retombe_sur_la_couleur_de_repli()
    {
        Assert.Equal("#FFB300", ColorHex.WebColor(""));
        Assert.Equal("#FFB300", ColorHex.WebColor("#abc"));
        Assert.Equal("#FFB300", ColorHex.Fallback);
    }

    [Fact]
    public void Un_seul_diese_est_retire_en_tete()
    {
        // "##7E57C2" fait encore 7 caractères une fois le premier dièse retiré : illisible.
        Assert.Equal("#FFB300", ColorHex.WebColor("##7E57C2"));
        // Sans dièse et sur 8 caractères, c'est encore du AARRGGBB.
        Assert.Equal("#7E57C2", ColorHex.WebColor("FF7E57C2"));
    }
}
