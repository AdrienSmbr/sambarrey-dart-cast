namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Intonation d'une annonce.
///
/// Les moteurs de synthèse n'exposent ni « cri » ni « chuchotement » natifs : on les
/// approche en jouant sur la hauteur de voix, la vitesse et le volume. Les valeurs sont
/// volontairement exagérées pour que la différence s'entende nettement à travers une pièce.
/// </summary>
public enum VoiceTone
{
    /// <summary>Ton neutre de commentateur.</summary>
    Normal,

    /// <summary>Cri : aigu, rapide, à fond.</summary>
    Shout,

    /// <summary>Chuchotement : grave, lent, très bas.</summary>
    Whisper,

    /// <summary>Pleurs : aigu et traînant.</summary>
    Cry,

    /// <summary>Rire moqueur : assez aigu et rapide.</summary>
    Laugh,

    /// <summary>Enthousiasme sincère.</summary>
    Excited,

    /// <summary>Solennel, façon annonce royale.</summary>
    Solemn,

    /// <summary>Déception appuyée.</summary>
    Disappointed,

    /// <summary>Surprise.</summary>
    Surprised,
}

/// <summary>Réglages de synthèse d'une intonation, relatifs à la voix normale (1 = inchangé).</summary>
public readonly record struct VoiceToneProfile(double Pitch, double SpeechRate, double Volume);

public static class VoiceToneExtensions
{
    public static VoiceToneProfile Profile(this VoiceTone tone) => tone switch
    {
        VoiceTone.Normal => new(Pitch: 1.0, SpeechRate: 1.0, Volume: 1.0),
        VoiceTone.Shout => new(Pitch: 1.6, SpeechRate: 1.35, Volume: 1.0),
        VoiceTone.Whisper => new(Pitch: 0.75, SpeechRate: 0.8, Volume: 0.28),
        VoiceTone.Cry => new(Pitch: 1.45, SpeechRate: 0.72, Volume: 0.85),
        VoiceTone.Laugh => new(Pitch: 1.5, SpeechRate: 1.15, Volume: 0.95),
        VoiceTone.Excited => new(Pitch: 1.3, SpeechRate: 1.2, Volume: 1.0),
        VoiceTone.Solemn => new(Pitch: 0.8, SpeechRate: 0.85, Volume: 1.0),
        VoiceTone.Disappointed => new(Pitch: 0.85, SpeechRate: 0.9, Volume: 0.9),
        VoiceTone.Surprised => new(Pitch: 1.55, SpeechRate: 1.1, Volume: 1.0),
        _ => throw new ArgumentOutOfRangeException(nameof(tone), tone, null),
    };
}
