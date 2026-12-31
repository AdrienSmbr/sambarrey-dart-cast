using System.Globalization;

namespace SambarreyDart.Presentation.Common;

/// <summary>Une couleur sRGB sur 8 bits par canal, sans dépendance à un type graphique.</summary>
public readonly record struct ArgbColor(byte A, byte R, byte G, byte B)
{
    /// <summary>Couleur opaque.</summary>
    public ArgbColor(byte r, byte g, byte b)
        : this(255, r, g, b)
    {
    }

    /// <summary>Opacité entre 0 et 1.</summary>
    public double Alpha => A / 255.0;

    /// <summary>Forme stockée en base et comprise par l'app comme par la page Chromecast : <c>#AARRGGBB</c>.</summary>
    public string ToHex() => string.Create(
        CultureInfo.InvariantCulture,
        $"#{A:X2}{R:X2}{G:X2}{B:X2}");

    public override string ToString() => ToHex();
}

/// <summary>Calculs de couleur partagés par tous les écrans : lecture des couleurs stockées et luminance.</summary>
public static class ColorMath
{
    /// <summary>Couleur d'avatar utilisée quand la fiche n'en porte pas d'exploitable.</summary>
    public static readonly ArgbColor FallbackAvatarColor = new(0x62, 0x00, 0xEE);

    /// <summary>En dessous, une couleur est tenue pour invisible.</summary>
    public const double MinVisibleAlpha = 0.15;

    /// <summary>
    /// Valeur linéaire de chacune des 256 valeurs d'un canal, calculée une fois : la luminance
    /// est demandée pour chaque avatar affiché, la puissance n'a pas à être refaite à chaque fois.
    /// </summary>
    private static readonly double[] LinearByChannel = BuildLinearTable();

    // ------------------------------------------------------------- LECTURE

    /// <summary>
    /// Lit <c>#RRGGBB</c> (opaque) ou <c>#AARRGGBB</c>. Toute autre forme est refusée,
    /// sans exception : ces chaînes viennent de la base, donc d'un import SQL ou d'une fiche ancienne.
    /// </summary>
    public static bool TryParseHex(string? hex, out ArgbColor color)
    {
        color = default;
        if (hex is null || (hex.Length != 7 && hex.Length != 9) || hex[0] != '#')
        {
            return false;
        }

        if (!uint.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        var alpha = hex.Length == 7 ? (byte)0xFF : (byte)(value >> 24);
        color = new ArgbColor(alpha, (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }

    /// <summary>
    /// Couleur d'un joueur, telle qu'elle est stockée en base (<c>#AARRGGBB</c>).
    ///
    /// Un avatar de repli vaut mieux qu'un écran qui plante sur une chaîne vide ou mal formée.
    /// Une couleur quasi transparente est traitée de la même façon : elle rendrait un rond
    /// invisible plutôt qu'une couleur.
    /// </summary>
    public static ArgbColor ParseOrFallback(string? hex)
    {
        if (!TryParseHex(hex, out var parsed))
        {
            return FallbackAvatarColor;
        }

        return parsed.Alpha < MinVisibleAlpha ? FallbackAvatarColor : parsed;
    }

    // ----------------------------------------------------------- LUMINANCE

    /// <summary>Luminance relative WCAG d'une couleur sRGB, entre 0 (noir) et 1 (blanc). L'opacité est ignorée.</summary>
    public static double RelativeLuminance(byte r, byte g, byte b) =>
        (0.2126 * LinearByChannel[r]) + (0.7152 * LinearByChannel[g]) + (0.0722 * LinearByChannel[b]);

    public static double RelativeLuminance(ArgbColor color) => RelativeLuminance(color.R, color.G, color.B);

    /// <summary>Luminance de la couleur stockée, après le même repli que <see cref="ParseOrFallback"/>.</summary>
    public static double RelativeLuminance(string? hex) => RelativeLuminance(ParseOrFallback(hex));

    /// <summary>Linéarisation sRGB, au seuil de la norme.</summary>
    private static double ToLinear(double channel) =>
        channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);

    private static double[] BuildLinearTable()
    {
        var table = new double[256];
        for (var value = 0; value < table.Length; value++)
        {
            table[value] = ToLinear(value / 255.0);
        }

        return table;
    }
}
