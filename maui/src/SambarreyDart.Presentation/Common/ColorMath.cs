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

/// <summary>
/// Calculs de couleur partagés par tous les écrans : lecture des couleurs stockées, luminance,
/// choix d'un texte lisible. La page Chromecast fait le même calcul de son côté (`readableTextOn`
/// dans `receiver.js`) : les deux doivent trancher pareil pour rester le même produit.
/// </summary>
public static class ColorMath
{
    /// <summary>Couleur d'avatar utilisée quand la fiche n'en porte pas d'exploitable.</summary>
    public static readonly ArgbColor FallbackAvatarColor = new(0x62, 0x00, 0xEE);

    /// <summary>Noir pur sur fond clair fatigue l'oeil ; cette encre reste dans les tons de l'app.</summary>
    public static readonly ArgbColor DarkInk = new(0x14, 0x12, 0x1A);

    public static readonly ArgbColor White = new(0xFF, 0xFF, 0xFF);

    /// <summary>En dessous, une couleur est tenue pour invisible.</summary>
    public const double MinVisibleAlpha = 0.15;

    /// <summary>Au-dessus, une surface est claire : on y écrit en sombre.</summary>
    public const double LightSurfaceLuminance = 0.45;

    /// <summary>Seuil AA pour du texte de grande taille : c'est le cas de tous les usages ici.</summary>
    public const double MinContrastRatio = 3.2;

    private const double ContrastStep = 0.08;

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

    /// <summary>Rapport de contraste WCAG entre deux couleurs opaques, entre 1 et 21.</summary>
    public static double ContrastRatio(ArgbColor a, ArgbColor b) =>
        ContrastRatio(RelativeLuminance(a), RelativeLuminance(b));

    // ------------------------------------------------------- TEXTE LISIBLE

    /// <summary>
    /// Noir ou blanc, celui des deux qui se lit sur <paramref name="background"/>.
    ///
    /// La lettre de l'avatar était blanche en dur : sur les couleurs claires de la
    /// palette (le turquoise, le mauve pâle) elle disparaissait dans le fond, ce qui
    /// donnait l'impression d'un rond vide ou transparent.
    /// </summary>
    public static ArgbColor ReadableTextOn(ArgbColor background) =>
        RelativeLuminance(background) > LightSurfaceLuminance ? DarkInk : White;

    /// <summary>
    /// Couleur du texte (<c>#AARRGGBB</c>) à poser sur la couleur stockée <paramref name="backgroundHex"/>.
    /// </summary>
    public static string ReadableTextOn(string? backgroundHex) =>
        ReadableTextOn(ParseOrFallback(backgroundHex)).ToHex();

    /// <summary>
    /// Version de <paramref name="color"/> lisible écrite sur <paramref name="background"/>.
    ///
    /// Sert aux textes teintés à la couleur du joueur, posés sur un fond à peine
    /// teinté : telle quelle, une couleur sombre sur le thème sombre (ou claire sur
    /// le thème clair) est illisible. On la rapproche du blanc ou du noir juste
    /// assez pour atteindre le contraste demandé : la teinte reste reconnaissable,
    /// ce qu'un remplacement par une couleur du thème perdrait.
    /// </summary>
    public static ArgbColor ReadableOn(ArgbColor color, ArgbColor background, double minRatio = MinContrastRatio)
    {
        var backgroundLuminance = RelativeLuminance(background);
        if (ContrastRatio(RelativeLuminance(color), backgroundLuminance) >= minRatio)
        {
            return color;
        }

        var target = backgroundLuminance < LightSurfaceLuminance ? White : DarkInk;
        var from = Oklab.From(color);
        var to = Oklab.From(target);

        // Même progression que l'ancienne app, au flottant près : le pas s'y cumulait en simple précision.
        var amount = (float)ContrastStep;
        while (amount < 1f)
        {
            // Le contraste est mesuré sur la couleur réellement rendue, arrondie sur 8 bits.
            var candidate = Oklab.Lerp(from, to, amount).ToArgb();
            if (ContrastRatio(RelativeLuminance(candidate), backgroundLuminance) >= minRatio)
            {
                return candidate;
            }

            amount += (float)ContrastStep;
        }

        return target;
    }

    /// <summary>Même chose sur les couleurs stockées ; rend <c>#AARRGGBB</c>.</summary>
    public static string ReadableOn(string? colorHex, string? backgroundHex, double minRatio = MinContrastRatio) =>
        ReadableOn(ParseOrFallback(colorHex), ParseOrFallback(backgroundHex), minRatio).ToHex();

    // -------------------------------------------------------------- INTERNE

    private static double ContrastRatio(double luminanceA, double luminanceB)
    {
        var first = luminanceA + 0.05;
        var second = luminanceB + 0.05;
        return first > second ? first / second : second / first;
    }

    /// <summary>
    /// Linéarisation sRGB. Le seuil est celui de la norme (0,04045) ; la page Chromecast écrit
    /// 0,03928, ce qui ne change rien : aucune valeur sur 8 bits ne tombe entre les deux.
    /// </summary>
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

    private static double FromLinear(double linear) =>
        linear <= 0.0031308 ? linear * 12.92 : (1.055 * Math.Pow(linear, 1.0 / 2.4)) - 0.055;

    /// <summary>
    /// Espace Oklab : c'est là que l'ancienne app mélangeait deux couleurs, ce qui garde la teinte
    /// en chemin au lieu de la griser comme le ferait un mélange canal par canal.
    /// </summary>
    private readonly record struct Oklab(double L, double A, double B, double Alpha)
    {
        public static Oklab From(ArgbColor color)
        {
            var r = LinearByChannel[color.R];
            var g = LinearByChannel[color.G];
            var b = LinearByChannel[color.B];

            var l = Math.Cbrt((0.4122214708 * r) + (0.5363325363 * g) + (0.0514459929 * b));
            var m = Math.Cbrt((0.2119034982 * r) + (0.6806995451 * g) + (0.1073969566 * b));
            var s = Math.Cbrt((0.0883024619 * r) + (0.2817188376 * g) + (0.6299787005 * b));

            return new Oklab(
                (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s),
                (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s),
                (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s),
                color.Alpha);
        }

        public static Oklab Lerp(Oklab start, Oklab stop, double fraction) => new(
            start.L + ((stop.L - start.L) * fraction),
            start.A + ((stop.A - start.A) * fraction),
            start.B + ((stop.B - start.B) * fraction),
            start.Alpha + ((stop.Alpha - start.Alpha) * fraction));

        public ArgbColor ToArgb()
        {
            var (r, g, b) = ToLinearRgb();
            return new ArgbColor(ToByte(Alpha), ToByte(FromLinear(r)), ToByte(FromLinear(g)), ToByte(FromLinear(b)));
        }

        /// <summary>Composantes linéaires, ramenées dans le gamut sRGB.</summary>
        private (double R, double G, double B) ToLinearRgb()
        {
            var l = L + (0.3963377774 * A) + (0.2158037573 * B);
            var m = L - (0.1055613458 * A) - (0.0638541728 * B);
            var s = L - (0.0894841775 * A) - (1.2914855480 * B);
            l = l * l * l;
            m = m * m * m;
            s = s * s * s;

            return (
                Math.Clamp((4.0767416621 * l) - (3.3077115913 * m) + (0.2309699292 * s), 0.0, 1.0),
                Math.Clamp((-1.2684380046 * l) + (2.6097574011 * m) - (0.3413193965 * s), 0.0, 1.0),
                Math.Clamp((-0.0041960863 * l) - (0.7034186147 * m) + (1.7076147010 * s), 0.0, 1.0));
        }

        private static byte ToByte(double channel) =>
            (byte)Math.Round(Math.Clamp(channel, 0.0, 1.0) * 255.0, MidpointRounding.AwayFromZero);
    }
}
