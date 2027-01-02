using SambarreyDart.Domain.Game;

namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Le chiffre qu'on vient de taper, énoncé à voix haute.
///
/// Rien à voir avec le commentateur des personas : c'est un simple accusé de
/// réception de la saisie (« triple 20 »), qu'on garde allumé même quand on coupe
/// les vannes. Les deux réglages sont donc indépendants.
///
/// Un clip par lancer possible et par langue, comme pour les voix de
/// personas : 20 chiffres × 3 multiplicateurs, plus le bull, le double bull et
/// le raté. Passer par des fichiers plutôt que par la synthèse garantit la
/// même voix à chaque fois : c'est le son le plus fréquent de la partie, une
/// voix qui change d'un lancer à l'autre s'entend immédiatement. Un fichier
/// manquant n'est pas une erreur : la synthèse reprend la main pour ce lancer
/// précis.
/// </summary>
public static class SpokenNumber
{
    /// <summary>Préfixe commun, pour retrouver les clips d'un coup d'oeil.</summary>
    private const string Prefix = "voice_num_";

    /// <summary>Repli de synthèse quand le clip de la volée entière n'a pas été généré.</summary>
    public const string TripleMissText = "trois merdes";

    /// <summary>
    /// Tous les lancers que le pavé peut produire, dans l'ordre du script de
    /// génération. Sert au script d'enregistrement et au test qui vérifie que
    /// chaque saisie possible a bien un nom de clip distinct.
    /// </summary>
    public static IReadOnlyList<(int BaseValue, int Multiplier)> AllThrows { get; } = BuildAllThrows();

    /// <summary>
    /// La volée entière jetée d'un coup, annoncée comme telle.
    ///
    /// Le bouton solde trois fléchettes en un appui : entendre « raté » une
    /// seule fois ne dit pas ce qui vient d'être saisi, et l'entendre trois
    /// fois serait pire. « Trois merdes » est ce que la table dit de toute
    /// façon.
    /// </summary>
    public static string TripleMissClipName(SpokenNumberLanguage language = SpokenNumberLanguage.French) =>
        $"{LanguagePrefix(language)}miss3";

    /// <summary>
    /// Nom du clip attendu (sans extension) pour ce lancer, dans la langue demandée.
    ///
    /// Le triple n'existe pas au bull : le pavé le ramène déjà au double, on ne
    /// génère donc pas de clip pour un cas que la saisie ne produit jamais.
    /// </summary>
    public static string ClipName(
        int baseValue,
        int multiplier,
        SpokenNumberLanguage language = SpokenNumberLanguage.French)
    {
        var prefix = LanguagePrefix(language);
        return baseValue == 0 ? $"{prefix}miss"
            : baseValue == 25 && multiplier >= 2 ? $"{prefix}dbull"
            : baseValue == 25 ? $"{prefix}bull"
            : multiplier == 2 ? $"{prefix}d{baseValue}"
            : multiplier == 3 ? $"{prefix}t{baseValue}"
            : $"{prefix}s{baseValue}";
    }

    /// <summary>
    /// Texte de repli, prononcé par la synthèse quand le clip n'existe pas.
    ///
    /// Le moteur de synthèse de l'app reste réglé en français : ce repli n'a donc de sens
    /// qu'en français, l'anglais s'appuyant entièrement sur ses clips.
    /// </summary>
    public static string Text(int baseValue, int multiplier) =>
        new DartThrowDisplay(baseValue, multiplier).SpokenText;

    /// <summary>
    /// L'anglais porte un préfixe de langue, pas le français : les clips
    /// français existaient avant que l'anglais soit une option, les renommer
    /// n'aurait rien apporté d'autre que de la friction avec les fichiers déjà
    /// générés. Le français reste donc la langue implicite du nom de fichier,
    /// comme il l'est du réglage par défaut.
    /// </summary>
    private static string LanguagePrefix(SpokenNumberLanguage language) => language switch
    {
        SpokenNumberLanguage.English => $"{Prefix}en_",
        _ => Prefix,
    };

    private static IReadOnlyList<(int BaseValue, int Multiplier)> BuildAllThrows()
    {
        var throws = new List<(int, int)>(63);
        for (var value = 1; value <= 20; value++)
        {
            throws.Add((value, 1));
            throws.Add((value, 2));
            throws.Add((value, 3));
        }

        throws.Add((25, 1));
        throws.Add((25, 2));
        throws.Add((0, 1));
        return throws;
    }
}
