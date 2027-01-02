namespace SambarreyDart.Domain.Common;

/// <summary>Conversion des couleurs stockées en base vers ce que lit un navigateur (télé, page web).</summary>
public static class ColorHex
{
    /// <summary>Couleur de repli quand la valeur stockée n'est ni <c>#AARRGGBB</c> ni <c>#RRGGBB</c>.</summary>
    public const string Fallback = "#FFB300";

    /// <summary>
    /// Les couleurs sont stockées au format Android <c>#AARRGGBB</c>, que le CSS lit
    /// comme du <c>#RRGGBBAA</c> : sans conversion, l'opacité passerait pour du rouge.
    /// </summary>
    public static string WebColor(string hex)
    {
        var cleaned = hex.StartsWith('#') ? hex[1..] : hex;
        return cleaned.Length switch
        {
            8 => "#" + cleaned[2..],
            6 => "#" + cleaned,
            _ => Fallback,
        };
    }
}
