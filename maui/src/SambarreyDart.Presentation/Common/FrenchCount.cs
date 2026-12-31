using System.Globalization;

namespace SambarreyDart.Presentation.Common;

/// <summary>Quantités écrites en français : « 1 partie », « 12 parties », « 4 210 lancers ».</summary>
public static class FrenchCount
{
    /// <summary>Espace fine insécable entre les milliers.</summary>
    private const string ThousandsSeparator = "\u202F";

    /// <summary>Le nombre ne se sépare pas de son nom en fin de ligne.</summary>
    private const string NoBreakSpace = "\u00A0";

    private static readonly NumberFormatInfo Format = new() { NumberGroupSeparator = ThousandsSeparator, NumberGroupSizes = [3] };

    public static string Number(long value) => value.ToString("#,0", Format);

    /// <summary>Le nombre et son nom, accordé : le pluriel commence à deux.</summary>
    /// <param name="count">La quantité.</param>
    /// <param name="singular">Le nom au singulier, avec son éventuel participe.</param>
    /// <param name="plural">Le pluriel ; un « s » ajouté au singulier par défaut.</param>
    public static string Of(long count, string singular, string? plural = null) =>
        $"{Number(count)}{NoBreakSpace}{(Math.Abs(count) < 2 ? singular : plural ?? singular + "s")}";
}
