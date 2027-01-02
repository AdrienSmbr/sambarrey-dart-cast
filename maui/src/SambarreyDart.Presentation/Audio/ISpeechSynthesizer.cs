namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Synthèse vocale de l'appareil, en français. L'app fournit l'implémentation.
///
/// Elle sert de repli quand une phrase n'a pas (encore) de clip enregistré : c'est un chemin
/// normal, pas un cas d'erreur. Les méthodes peuvent être appelées depuis n'importe quel fil.
/// </summary>
public interface ISpeechSynthesizer
{
    /// <summary>
    /// Voix réellement retenue, ou la raison pour laquelle la synthèse se tait (voir
    /// <see cref="VoiceStatusMessages"/>). Affichée dans les réglages pour diagnostic : c'est elle
    /// qui explique une phrase qui sort en anglais ou avec une voix inattendue.
    /// </summary>
    string VoiceStatus { get; }

    /// <summary>Levé quand <see cref="VoiceStatus"/> change.</summary>
    event EventHandler? VoiceStatusChanged;

    /// <summary>
    /// Prononce la phrase avec l'intonation demandée (hauteur, débit et volume de
    /// <see cref="VoiceToneExtensions.Profile"/>), et ne se termine qu'à la fin de la phrase.
    ///
    /// Sans voix française disponible, la tâche se termine tout de suite sans rien dire : mieux
    /// vaut le silence qu'une phrase française dite par une voix anglaise.
    /// </summary>
    Task SpeakAsync(string text, VoiceTone tone, CancellationToken cancellationToken = default);

    /// <summary>Coupe la phrase en cours et vide ce que le moteur avait en attente.</summary>
    void Stop();
}
