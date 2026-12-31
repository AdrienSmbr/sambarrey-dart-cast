namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Langue de l'annonce du chiffre tapé.
///
/// Indépendante de la langue des vannes du commentateur (toujours en
/// français) : c'est un simple accusé de réception de la saisie, pas un
/// commentaire, et certains préfèrent l'entendre comme à la télé anglaise
/// (« double twenty ») plutôt qu'en français.
/// </summary>
public enum SpokenNumberLanguage
{
    French,
    English,
}

public static class SpokenNumberLanguageExtensions
{
    /// <summary>Toutes les langues proposées.</summary>
    public static IReadOnlyList<SpokenNumberLanguage> All { get; } =
        [SpokenNumberLanguage.French, SpokenNumberLanguage.English];

    /// <summary>Nom enregistré dans les préférences (celui de l'ancienne app).</summary>
    public static string StorageName(this SpokenNumberLanguage language) => language switch
    {
        SpokenNumberLanguage.English => "ENGLISH",
        _ => "FRENCH",
    };

    /// <summary>Une valeur absente ou inconnue retombe sur le français.</summary>
    public static SpokenNumberLanguage ParseSpokenNumberLanguage(string? stored) => stored switch
    {
        "ENGLISH" => SpokenNumberLanguage.English,
        _ => SpokenNumberLanguage.French,
    };
}
