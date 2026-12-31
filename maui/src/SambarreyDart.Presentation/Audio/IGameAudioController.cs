namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Point d'entrée unique du son en jeu.
///
/// Les bruitages sont des clips embarqués et les annonces viennent de la synthèse vocale du
/// système, dont on module hauteur, débit et volume pour obtenir des intonations marquées
/// (cri, chuchotement, pleurs…) : voir <see cref="VoiceTone"/>.
///
/// Une annonce peut aussi être une vraie voix enregistrée (voir docs/enregistrement-voix.md) :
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

    /// <summary>Joue le bruitage de l'évènement, s'il en a un et que son clip existe.</summary>
    void Play(GameSoundEvent gameEvent);

    /// <summary>Met une phrase du commentateur dans la file.</summary>
    void Speak(Announcement announcement);

    /// <summary>
    /// Énonce le lancer qui vient d'être saisi (« triple 20 »).
    ///
    /// Volontairement séparé de <see cref="Speak"/> : c'est un accusé de réception de la
    /// saisie, pas un commentaire, et il reste utile quand on a coupé les vannes
    /// des personas. Voir <see cref="SpokenNumber"/>.
    /// </summary>
    void SpeakNumber(int baseValue, int multiplier);

    /// <summary>
    /// Énonce la volée entière soldée d'un coup (« trois merdes »).
    ///
    /// Même voie que <see cref="SpeakNumber"/> (c'est le même accusé de réception d'une
    /// touche), mais un seul clip pour trois fléchettes : répéter « raté » trois
    /// fois ferait durer la saisie plus longtemps que la volée.
    /// </summary>
    void SpeakTripleMiss();

    /// <summary>Fait taire le commentateur et vide sa file.</summary>
    void StopSpeaking();
}

/// <summary>Contrôleur muet, utilisé dans les aperçus, les tests et quand le son est totalement désactivé.</summary>
public sealed class NoOpGameAudioController : IGameAudioController
{
    public static NoOpGameAudioController Instance { get; } = new();

    public string VoiceStatus => VoiceStatusMessages.SoundDisabled;

    public event EventHandler? VoiceStatusChanged
    {
        add { }
        remove { }
    }

    public void UpdateSettings(GameAudioSettings settings)
    {
    }

    public void Handle(GameSoundEvent gameEvent)
    {
    }

    public void Play(GameSoundEvent gameEvent)
    {
    }

    public void Speak(Announcement announcement)
    {
    }

    public void SpeakNumber(int baseValue, int multiplier)
    {
    }

    public void SpeakTripleMiss()
    {
    }

    public void StopSpeaking()
    {
    }

    public void Dispose()
    {
    }
}
