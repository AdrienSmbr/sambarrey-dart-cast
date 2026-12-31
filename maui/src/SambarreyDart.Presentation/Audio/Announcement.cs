namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Une phrase à énoncer, avec l'intonation qui va avec.
///
/// <see cref="VoiceClipName"/> est le nom du clip attendu si cette ligne précise a été
/// enregistrée par une vraie voix : quand le fichier existe, il remplace la
/// synthèse vocale pour cette annonce. Absent, on retombe sur la synthèse : même
/// principe que les sons optionnels ailleurs dans l'app.
/// </summary>
public sealed record Announcement(
    string Text,
    VoiceTone Tone = VoiceTone.Normal,
    string? VoiceClipName = null);
