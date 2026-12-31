namespace SambarreyDart.Presentation.Audio;

/// <summary>Une voix de synthèse telle que le moteur de l'appareil la décrit.</summary>
/// <param name="Name">Nom exposé par le moteur.</param>
/// <param name="Language">Code de langue : « fr », « fr-FR », « fr_FR », « fra »…</param>
/// <param name="Quality">Qualité annoncée par le moteur : plus c'est grand, mieux c'est.</param>
/// <param name="RequiresNetwork">Vrai si la voix ne parle qu'en ligne.</param>
/// <param name="IsInstalled">Faux si les données de la voix ne sont pas téléchargées.</param>
public sealed record SpeechVoice(
    string Name,
    string Language,
    int Quality = 0,
    bool RequiresNetwork = false,
    bool IsInstalled = true);

/// <summary>
/// Choix de la voix française du commentateur parmi celles de l'appareil. Règle pure, à
/// l'usage de l'implémentation de <see cref="ISpeechSynthesizer"/>.
/// </summary>
public static class FrenchVoiceSelector
{
    /// <summary>
    /// Juste après son démarrage, un moteur peut renvoyer une liste de voix vide ou incomplète le
    /// temps de finir son propre chargement : on redemande quelques fois avant de renoncer.
    /// </summary>
    public const int MaxSelectionAttempts = 5;

    public const int SelectionRetryDelayMs = 400;

    /// <summary>
    /// Marqueurs de voix féminines dans les noms exposés par les moteurs
    /// (Google écrit par exemple « fr-fr-x-vlf#female_1-local »).
    /// </summary>
    private static readonly string[] FemaleVoiceHints = ["female", "femme", "feminine"];

    /// <summary>Codes langue du français, selon le moteur : ISO 639-1, 639-2/T ou 639-2/B.</summary>
    private static readonly string[] FrenchLanguageCodes = ["fr", "fra", "fre"];

    /// <summary>
    /// Les moteurs ne s'accordent pas sur le code langue : les uns exposent
    /// « fr », les autres le code à trois lettres « fra » (voire « fre »). Ne comparer
    /// qu'à « fr » écartait toutes les voix des seconds, et l'app finissait par parler
    /// avec la voix par défaut du système.
    /// </summary>
    public static bool IsFrench(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return false;
        }

        var trimmed = language.Trim();
        var separator = trimmed.IndexOfAny(['-', '_']);
        var code = (separator < 0 ? trimmed : trimmed[..separator]).ToLowerInvariant();
        return Array.IndexOf(FrenchLanguageCodes, code) >= 0;
    }

    /// <summary>
    /// Le moteur expose souvent plusieurs voix françaises de qualités très
    /// différentes, et la voix par défaut est rarement la meilleure.
    ///
    /// On privilégie une voix masculine, pour rester cohérent avec les clips
    /// enregistrés : sans ce filtre, le commentateur changeait de genre entre
    /// une phrase jouée depuis un fichier et une phrase synthétisée.
    /// </summary>
    /// <returns>La voix à retenir, ou null si aucune voix française n'est disponible.</returns>
    public static SpeechVoice? SelectBest(IEnumerable<SpeechVoice> voices)
    {
        var french = voices.Where(voice => IsFrench(voice.Language) && voice.IsInstalled).ToList();

        // Les moteurs n'exposent pas le genre autrement que dans le nom de la
        // voix. On procède par exclusion des voix explicitement féminines plutôt que
        // par recherche d'un marqueur masculin, que beaucoup de moteurs n'écrivent
        // nulle part. Préférence, pas garantie : si tout est écarté, on reprend tout.
        var notFeminine = french.Where(voice => !IsFeminine(voice)).ToList();
        var pool = notFeminine.Count > 0 ? notFeminine : french;

        // Une voix réseau muette hors ligne ne lève rien : le moteur reprend
        // silencieusement sa voix par défaut, en anglais la plupart du temps.
        // On ne la retient donc que faute de mieux.
        return BestQuality(pool.Where(voice => !voice.RequiresNetwork)) ?? BestQuality(pool);
    }

    private static bool IsFeminine(SpeechVoice voice)
    {
        var name = voice.Name.ToLowerInvariant();
        return FemaleVoiceHints.Any(hint => name.Contains(hint, StringComparison.Ordinal));
    }

    /// <summary>La première voix de la meilleure qualité, dans l'ordre du moteur.</summary>
    private static SpeechVoice? BestQuality(IEnumerable<SpeechVoice> voices)
    {
        SpeechVoice? best = null;
        foreach (var voice in voices)
        {
            if (best is null || voice.Quality > best.Quality)
            {
                best = voice;
            }
        }

        return best;
    }
}
