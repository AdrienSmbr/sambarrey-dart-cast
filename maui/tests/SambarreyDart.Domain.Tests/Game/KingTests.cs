using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

public class KingTests
{
    [Theory]
    [InlineData("Adrien")]
    [InlineData("adrien")]
    [InlineData("ADRIEN")]
    [InlineData("  Adrien  ")]
    [InlineData("Adrién")]
    [InlineData("ÀDRÏEN")]
    [InlineData("Adrie\u0301n")] // accent déjà décomposé
    public void Le_roi_est_reconnu_sans_tenir_compte_de_la_casse_des_accents_ni_des_espaces(string name)
    {
        Assert.True(King.IsKing(name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Laura")]
    [InlineData("Adrienne")]
    [InlineData("Adrien S")]
    [InlineData("Adri en")]
    [InlineData("Hadrien")]
    public void Les_autres_prenoms_ne_sont_pas_le_roi(string name)
    {
        Assert.False(King.IsKing(name));
    }
}
