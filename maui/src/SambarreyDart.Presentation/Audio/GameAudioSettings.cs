namespace SambarreyDart.Presentation.Audio;

/// <summary>Réglages du son en cours de partie, pilotés depuis les préférences.</summary>
/// <param name="SoundEffectsEnabled">Bruitages.</param>
/// <param name="VoiceAnnouncementsEnabled">Vannes du commentateur.</param>
/// <param name="SpokenNumbersEnabled">Annonce du chiffre tapé, indépendante des vannes des personas.</param>
/// <param name="SpokenNumbersLanguage">Langue de l'annonce du chiffre.</param>
/// <param name="EffectsVolume">Volume des clips, entre 0 et 1.</param>
public sealed record GameAudioSettings(
    bool SoundEffectsEnabled = true,
    bool VoiceAnnouncementsEnabled = false,
    bool SpokenNumbersEnabled = true,
    SpokenNumberLanguage SpokenNumbersLanguage = SpokenNumberLanguage.French,
    double EffectsVolume = 1.0);
