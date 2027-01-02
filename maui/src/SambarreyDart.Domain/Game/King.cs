using System.Globalization;
using System.Text;

namespace SambarreyDart.Domain.Game;

/// <summary>
/// Le roi, celui à qui l'on doit des égards particuliers.
///
/// C'est une règle de la maison, pas une décoration d'écran : elle décide du
/// titre de l'écran de victoire, de ce qu'on envoie à la télé, et de
/// l'invalidation d'une partie où le roi s'est fait sortir. Elle vit donc avec
/// les autres règles plutôt que dans une vue, où la couche Cast ne
/// pourrait pas la lire sans dépendre de l'affichage.
/// </summary>
public static class King
{
    private const string KingName = "adrien";

    /// <summary>
    /// Comparaison insensible à la casse et aux accents : le prénom est saisi à la
    /// main sur la fiche joueur, « Adrien » et « adrien » désignent le même roi.
    /// </summary>
    public static bool IsKing(string name)
    {
        var decomposed = name.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);

        var stripped = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            // Les accents décomposés sont des marques sans chasse : on les retire.
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) stripped.Append(c);
        }

        return stripped.ToString() == KingName;
    }
}
