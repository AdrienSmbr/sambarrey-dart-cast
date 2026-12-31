using System.Globalization;
using System.Text;

namespace SambarreyDart.Data.Transfer;

/// <summary>Rapprochement des joueurs par leur nom, d'une base à l'autre.</summary>
public static class PlayerNames
{
    /// <summary>
    /// La forme d'un nom qui sert à reconnaître un même joueur : sans casse, sans accents, sans
    /// espaces. « Éloïse », « eloise » et « ELOISE  » désignent la même personne.
    /// </summary>
    public static string Normalize(string name)
    {
        var decomposed = name.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (char.IsWhiteSpace(character)) continue;
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark) continue;
            builder.Append(char.ToLowerInvariant(character));
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
