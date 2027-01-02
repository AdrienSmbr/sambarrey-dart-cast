using SambarreyDart.Presentation.Common;

namespace SambarreyDart.Presentation.Tests.Common;

public class ColorMathTests
{
    private static ArgbColor Hex(string hex)
    {
        Assert.True(ColorMath.TryParseHex(hex, out var color), hex);
        return color;
    }

    // ------------------------------------------------------------- LECTURE

    [Fact]
    public void Une_couleur_sans_opacite_ecrite_est_opaque()
    {
        Assert.Equal(new ArgbColor(0xFF, 0xFF, 0x6D, 0x00), Hex("#FF6D00"));
        Assert.Equal(new ArgbColor(0xFF, 0xFF, 0x6D, 0x00), Hex("#ff6d00"));
    }

    [Fact]
    public void Le_format_de_la_base_porte_l_opacite_en_tete()
    {
        Assert.Equal(new ArgbColor(0x80, 0x12, 0x34, 0x56), Hex("#80123456"));
        Assert.Equal(new ArgbColor(0xFF, 0x62, 0x00, 0xEE), Hex("#FF6200EE"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#")]
    [InlineData("FF6D00")]
    [InlineData("#FFF")]
    [InlineData("#FF6D0")]
    [InlineData("#FF6D0000A")]
    [InlineData("#GGGGGG")]
    [InlineData("#+12345")]
    [InlineData(" #FF6D00")]
    [InlineData("rouge")]
    public void Une_chaine_mal_formee_est_refusee_sans_lever(string? hex)
    {
        Assert.False(ColorMath.TryParseHex(hex, out _));
    }

    [Fact]
    public void Une_couleur_inexploitable_retombe_sur_l_avatar_de_repli()
    {
        var fallback = new ArgbColor(0xFF, 0x62, 0x00, 0xEE);

        Assert.Equal(fallback, ColorMath.FallbackAvatarColor);
        Assert.Equal(fallback, ColorMath.ParseOrFallback(null));
        Assert.Equal(fallback, ColorMath.ParseOrFallback(""));
        Assert.Equal(fallback, ColorMath.ParseOrFallback("pas une couleur"));
        Assert.Equal(new ArgbColor(0xFF, 0x1D, 0xE9, 0xB6), ColorMath.ParseOrFallback("#FF1DE9B6"));
    }

    [Fact]
    public void Une_couleur_quasi_transparente_retombe_aussi_sur_le_repli()
    {
        // Seuil à 15 % d'opacité : 38/255 est en dessous, 39/255 au-dessus.
        Assert.Equal(ColorMath.FallbackAvatarColor, ColorMath.ParseOrFallback("#00FF6D00"));
        Assert.Equal(ColorMath.FallbackAvatarColor, ColorMath.ParseOrFallback("#26FF6D00"));
        Assert.Equal(new ArgbColor(0x27, 0xFF, 0x6D, 0x00), ColorMath.ParseOrFallback("#27FF6D00"));
    }

    [Fact]
    public void Une_couleur_se_reecrit_au_format_de_la_base()
    {
        Assert.Equal("#FF14121A", new ArgbColor(0x14, 0x12, 0x1A).ToHex());
        Assert.Equal("#8012AB56", new ArgbColor(0x80, 0x12, 0xAB, 0x56).ToHex());
        Assert.Equal("#8012AB56", new ArgbColor(0x80, 0x12, 0xAB, 0x56).ToString());
    }

    // ----------------------------------------------------------- LUMINANCE

    [Fact]
    public void La_luminance_va_du_noir_au_blanc_avec_les_coefficients_wcag()
    {
        Assert.Equal(0.0, ColorMath.RelativeLuminance(0, 0, 0), 12);
        Assert.Equal(1.0, ColorMath.RelativeLuminance(255, 255, 255), 12);
        Assert.Equal(0.2126, ColorMath.RelativeLuminance(255, 0, 0), 12);
        Assert.Equal(0.7152, ColorMath.RelativeLuminance(0, 255, 0), 12);
        Assert.Equal(0.0722, ColorMath.RelativeLuminance(0, 0, 255), 12);
    }

    [Theory]
    [InlineData("#808080", 0.21586050011389923)]
    [InlineData("#FF6D00", 0.3219727839076466)]
    [InlineData("#6200EE", 0.08769716928258305)]
    [InlineData("#1DE9B6", 0.6191643659529338)]
    [InlineData("#FF14121A", 0.00655916280649905)]
    public void La_luminance_suit_la_linearisation_srgb(string hex, double expected)
    {
        Assert.Equal(expected, ColorMath.RelativeLuminance(Hex(hex)), 12);
        Assert.Equal(expected, ColorMath.RelativeLuminance(hex), 12);
    }

    [Fact]
    public void L_opacite_ne_change_pas_la_luminance()
    {
        Assert.Equal(
            ColorMath.RelativeLuminance(Hex("#FF6D00")),
            ColorMath.RelativeLuminance(Hex("#40FF6D00")));
    }
}
