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
        Assert.Equal("#FF14121A", ColorMath.DarkInk.ToHex());
        Assert.Equal("#FFFFFFFF", ColorMath.White.ToHex());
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

    // ------------------------------------------------------- TEXTE LISIBLE

    [Theory]
    [InlineData("#FFFFFF", "#FF14121A")]
    [InlineData("#000000", "#FFFFFFFF")]
    [InlineData("#FF1DE9B6", "#FF14121A")] // le turquoise clair de la palette
    [InlineData("#FFE1BEE7", "#FF14121A")] // le mauve pâle
    [InlineData("#FFFFF59D", "#FF14121A")]
    [InlineData("#FF6200EE", "#FFFFFFFF")] // le violet de repli
    [InlineData("#FFFF6D00", "#FFFFFFFF")] // l'orange du bandeau de tour
    [InlineData("#FF0D47A1", "#FFFFFFFF")]
    public void Le_texte_est_sombre_sur_une_couleur_claire_et_blanc_sur_une_couleur_sombre(
        string background,
        string expected)
    {
        Assert.Equal(expected, ColorMath.ReadableTextOn(background));
        Assert.Equal(expected, ColorMath.ReadableTextOn(Hex(background)).ToHex());
    }

    [Fact]
    public void La_bascule_se_fait_a_45_pour_cent_de_luminance_strictement()
    {
        // Gris 178 : luminance 0,4452, gris 179 : 0,4508.
        Assert.Equal(ColorMath.White, ColorMath.ReadableTextOn(new ArgbColor(178, 178, 178)));
        Assert.Equal(ColorMath.DarkInk, ColorMath.ReadableTextOn(new ArgbColor(179, 179, 179)));
        Assert.Equal(0.45, ColorMath.LightSurfaceLuminance);
    }

    [Fact]
    public void Une_couleur_illisible_recoit_le_texte_de_la_couleur_de_repli()
    {
        Assert.Equal("#FFFFFFFF", ColorMath.ReadableTextOn("n'importe quoi"));
        Assert.Equal("#FFFFFFFF", ColorMath.ReadableTextOn((string?)null));
    }

    /// <summary>
    /// La page Chromecast choisit la couleur de l'initiale avec son propre calcul (seuil de
    /// linéarisation 0,03928, nombres en double précision) et l'ancienne app avec celui de Compose
    /// (seuil 0,04045, résultat en simple précision). Sur les 16,7 millions de couleurs possibles,
    /// les trois doivent trancher pareil, sinon l'avatar de la télé et celui de la tablette
    /// n'auraient pas la même lettre.
    /// </summary>
    [Fact]
    public void L_app_la_page_chromecast_et_l_ancienne_app_tranchent_pareil_sur_toutes_les_couleurs()
    {
        var receiver = new double[256];
        var compose = new double[256];
        for (var value = 0; value < 256; value++)
        {
            var c = value / 255.0;
            receiver[value] = c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);

            double f = value / 255.0f;
            compose[value] = f >= 0.04045 ? Math.Pow((f / 1.055) + (0.055 / 1.055), 2.4) : f / 12.92;
        }

        var disagreements = 0;
        for (var r = 0; r < 256; r++)
        {
            for (var g = 0; g < 256; g++)
            {
                for (var b = 0; b < 256; b++)
                {
                    var ours = ColorMath.RelativeLuminance((byte)r, (byte)g, (byte)b) > 0.45;
                    var page = (0.2126 * receiver[r]) + (0.7152 * receiver[g]) + (0.0722 * receiver[b]) > 0.45;
                    var legacy =
                        (float)((0.2126 * compose[r]) + (0.7152 * compose[g]) + (0.0722 * compose[b])) > 0.45f;
                    if (ours != page || ours != legacy)
                    {
                        disagreements++;
                    }
                }
            }
        }

        Assert.Equal(0, disagreements);
    }

    // ------------------------------------------------------------ CONTRASTE

    [Fact]
    public void Le_contraste_va_de_1_a_21_et_ne_depend_pas_de_l_ordre()
    {
        var black = new ArgbColor(0, 0, 0);
        var white = new ArgbColor(255, 255, 255);

        Assert.Equal(21.0, ColorMath.ContrastRatio(black, white), 9);
        Assert.Equal(21.0, ColorMath.ContrastRatio(white, black), 9);
        Assert.Equal(1.0, ColorMath.ContrastRatio(white, white), 9);
    }

    [Fact]
    public void Une_couleur_deja_lisible_n_est_pas_touchee()
    {
        var orange = Hex("#FF6D00");
        var darkSurface = Hex("#121212");

        Assert.True(ColorMath.ContrastRatio(orange, darkSurface) >= 3.2);
        Assert.Equal(orange, ColorMath.ReadableOn(orange, darkSurface));
    }

    [Fact]
    public void Une_couleur_sombre_sur_le_theme_sombre_est_eclaircie_juste_assez()
    {
        var navy = Hex("#0D47A1");
        var darkSurface = Hex("#121212");
        Assert.True(ColorMath.ContrastRatio(navy, darkSurface) < 3.2);

        var readable = ColorMath.ReadableOn(navy, darkSurface);

        Assert.True(ColorMath.ContrastRatio(readable, darkSurface) >= 3.2);
        Assert.True(ColorMath.RelativeLuminance(readable) > ColorMath.RelativeLuminance(navy));
        // Juste assez : la teinte reste reconnaissable, le bleu domine toujours.
        Assert.NotEqual(ColorMath.White, readable);
        Assert.True(readable.B > readable.R && readable.B > readable.G);
        Assert.Equal(255, readable.A);
    }

    [Fact]
    public void Une_couleur_claire_sur_le_theme_clair_est_assombrie_juste_assez()
    {
        var paleYellow = Hex("#FFF59D");
        var lightSurface = Hex("#FFFBFE");
        Assert.True(ColorMath.ContrastRatio(paleYellow, lightSurface) < 3.2);

        var readable = ColorMath.ReadableOn(paleYellow, lightSurface);

        Assert.True(ColorMath.ContrastRatio(readable, lightSurface) >= 3.2);
        Assert.True(ColorMath.RelativeLuminance(readable) < ColorMath.RelativeLuminance(paleYellow));
        Assert.NotEqual(ColorMath.DarkInk, readable);
        // Toujours un jaune : le bleu reste le canal le plus faible.
        Assert.True(readable.B < readable.R && readable.B < readable.G);
    }

    [Fact]
    public void Un_contraste_inatteignable_rend_le_blanc_ou_l_encre_sombre()
    {
        Assert.Equal(ColorMath.White, ColorMath.ReadableOn(Hex("#0D47A1"), Hex("#121212"), minRatio: 30));
        Assert.Equal(ColorMath.DarkInk, ColorMath.ReadableOn(Hex("#FFF59D"), Hex("#FFFBFE"), minRatio: 30));
    }

    [Fact]
    public void Un_gris_melange_au_blanc_reste_gris()
    {
        // Le mélange ne doit pas inventer de teinte en chemin.
        var readable = ColorMath.ReadableOn(Hex("#202020"), Hex("#121212"));

        Assert.True(Math.Abs(readable.R - readable.G) <= 1 && Math.Abs(readable.G - readable.B) <= 1);
        Assert.True(ColorMath.ContrastRatio(readable, Hex("#121212")) >= 3.2);
    }

    [Fact]
    public void La_version_sur_chaines_applique_les_memes_replis()
    {
        Assert.Equal("#FFFF6D00", ColorMath.ReadableOn("#FF6D00", "#121212"));
        Assert.Equal(
            ColorMath.ReadableOn(Hex("#0D47A1"), Hex("#121212")).ToHex(),
            ColorMath.ReadableOn("#FF0D47A1", "#FF121212"));
        // Couleur illisible : c'est le violet de repli qu'on rend lisible.
        Assert.Equal(
            ColorMath.ReadableOn(ColorMath.FallbackAvatarColor, Hex("#121212")).ToHex(),
            ColorMath.ReadableOn("???", "#FF121212"));
    }
}
