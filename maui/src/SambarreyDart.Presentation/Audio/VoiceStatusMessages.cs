namespace SambarreyDart.Presentation.Audio;

/// <summary>Textes d'état de la synthèse vocale, affichés dans les réglages pour diagnostic.</summary>
public static class VoiceStatusMessages
{
    public const string Initializing = "Synthèse vocale en cours d'initialisation…";

    public const string Unavailable = "Synthèse vocale indisponible sur cet appareil";

    public const string NoFrenchVoiceInstalled = "Aucune voix française installée : annonces synthétiques coupées";

    public const string NoFrenchVoiceFound = "Aucune voix française trouvée : annonces synthétiques coupées";

    /// <summary>État du contrôleur muet.</summary>
    public const string SoundDisabled = "Son désactivé";

    /// <summary>Exemple : « Voix : Thomas (fr-FR) ».</summary>
    public static string Selected(string voiceName, string language) => $"Voix : {voiceName} ({language})";

    public static string Selected(SpeechVoice voice) => Selected(voice.Name, voice.Language);
}
