using System.Globalization;
using SambarreyDart.Presentation.Common;

namespace SambarreyDart.Ui.Components;

/// <summary>Traductions vers le CSS : couleurs stockées au format Android, nombres sans virgule.</summary>
public static class Css
{
    private const string LightInk = "#FFFFFF";
    private const string DarkInk = "#0A120F";

    /// <summary>Couleur CSS d'une couleur stockée. Le CSS lirait <c>#AARRGGBB</c> comme du <c>#RRGGBBAA</c>.</summary>
    public static string Color(string? storedHex)
    {
        var color = ColorMath.ParseOrFallback(storedHex);
        return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    /// <summary>Encre lisible sur cette couleur, avec le même seuil que la page de la télé : une initiale ne change pas d'un écran à l'autre.</summary>
    public static string InkOn(string? storedHex) =>
        ColorMath.RelativeLuminance(storedHex) < 0.45 ? LightInk : DarkInk;

    /// <summary>Nombre pour une valeur CSS ou SVG : toujours un point décimal, quelle que soit la langue.</summary>
    public static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
