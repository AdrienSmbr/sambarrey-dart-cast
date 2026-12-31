namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Point d'entrée unique du son en jeu.
///
/// Les bruitages sont des clips embarqués et les annonces viennent de la synthèse vocale du
/// système, dont on module hauteur, débit et volume pour obtenir des intonations marquées
/// (cri, chuchotement, pleurs…) : voir <see cref="VoiceTone"/>.
///
/// Une annonce peut aussi être une vraie voix enregistrée (voir <see cref="Announcement.VoiceClipName"/>) :
/// si le clip attendu existe, il remplace la synthèse pour cette ligne précise, sans rien à
/// changer côté appelant.
/// </summary>
public interface IGameAudioController : IDisposable
{
    /// <summary>Voix de synthèse réellement retenue, affichée dans les réglages pour diagnostic.</summary>
    string VoiceStatus { get; }

    /// <summary>Levé quand <see cref="VoiceStatus"/> change.</summary>
    event EventHandler? VoiceStatusChanged;

    /// <summary>Applique les réglages de l'utilisateur ; couper une voix fait taire ce qui sort déjà.</summary>
    void UpdateSettings(GameAudioSettings settings);

    /// <summary>
    /// Tout ce qu'un évènement de jeu fait entendre : bruitage immédiat, chiffre énoncé si le
    /// lancer vient d'être saisi, puis phrase choisie dans la personnalité du joueur concerné.
    /// </summary>
    void Handle(GameSoundEvent gameEvent);
}
