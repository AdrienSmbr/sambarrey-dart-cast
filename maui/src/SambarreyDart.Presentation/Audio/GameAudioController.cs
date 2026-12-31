namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Le son de la partie : décide quel clip jouer, quelle phrase dire, dans quel ordre, et se
/// rabat sur la synthèse vocale quand un clip n'existe pas. Ne touche à aucun matériel : la
/// lecture passe par <see cref="ISoundPlayer"/> et <see cref="ISpeechSynthesizer"/>.
///
/// Trois voies indépendantes :
/// - les bruitages partent tout de suite et peuvent se superposer ;
/// - le chiffre tapé part tout de suite lui aussi, sans attendre le commentateur ;
/// - le commentateur (clips de personas et synthèse) passe par une file strictement
///   séquentielle : il ne parle pas par-dessus lui-même.
///
/// Un clip absent n'est jamais une erreur. Un bruitage sans fichier reste silencieux, une
/// phrase sans fichier est dite par la synthèse.
/// </summary>
public sealed class GameAudioController : IGameAudioController
{
    /// <summary>
    /// Taille de la file des annonces. Bornée et à éviction du plus ancien : quand ça
    /// s'enchaîne vite, mieux vaut perdre un vieux commentaire que prendre du
    /// retard sur la partie.
    /// </summary>
    public const int VoiceQueueCapacity = 8;

    /// <summary>Débit très pessimiste, uniquement là pour dimensionner le garde-fou de la synthèse.</summary>
    private const long MsPerCharacter = 140;
    private const long MinUtteranceTimeoutMs = 1_500;
    private const long MaxUtteranceTimeoutMs = 12_000;

    private readonly ISoundPlayer _soundPlayer;
    private readonly ISpeechSynthesizer _synthesizer;
    private readonly Random? _random;
    private readonly TimeProvider _timeProvider;

    private readonly object _gate = new();
    private readonly Queue<VoiceRequest> _voiceQueue = new();
    private bool _pumping;
    private bool _released;
    private CancellationTokenSource? _currentAnnouncement;

    private volatile GameAudioSettings _settings;

    /// <param name="soundPlayer">Lecture des clips.</param>
    /// <param name="synthesizer">Synthèse vocale de repli.</param>
    /// <param name="settings">Réglages de départ ; ceux par défaut si absents.</param>
    /// <param name="random">Tirage des phrases ; le hasard partagé si absent.</param>
    /// <param name="timeProvider">Horloge du garde-fou de la synthèse ; celle du système si absente.</param>
    public GameAudioController(
        ISoundPlayer soundPlayer,
        ISpeechSynthesizer synthesizer,
        GameAudioSettings? settings = null,
        Random? random = null,
        TimeProvider? timeProvider = null)
    {
        _soundPlayer = soundPlayer ?? throw new ArgumentNullException(nameof(soundPlayer));
        _synthesizer = synthesizer ?? throw new ArgumentNullException(nameof(synthesizer));
        _settings = settings ?? new GameAudioSettings();
        _random = random;
        _timeProvider = timeProvider ?? TimeProvider.System;

        _synthesizer.VoiceStatusChanged += OnVoiceStatusChanged;
    }

    /// <summary>Une entrée de la file : une phrase, et le réglage qui l'autorise.</summary>
    /// <param name="Announcement">La phrase.</param>
    /// <param name="IsNumber">Vrai pour l'annonce d'un chiffre, faux pour un commentaire de persona.</param>
    private readonly record struct VoiceRequest(Announcement Announcement, bool IsNumber);

    public event EventHandler? VoiceStatusChanged;

    /// <summary>Réglages en vigueur.</summary>
    public GameAudioSettings Settings => _settings;

    public string VoiceStatus => _synthesizer.VoiceStatus;

    /// <summary>
    /// Durée au-delà de laquelle on n'attend plus la fin d'une phrase de synthèse.
    ///
    /// Un moteur qui ne rappelle jamais (ça arrive après un redémarrage du
    /// service) bloquerait la file pour toute la partie : on borne l'attente
    /// sur la longueur du texte plutôt que d'attendre indéfiniment.
    /// </summary>
    public static TimeSpan UtteranceTimeout(string text) =>
        TimeSpan.FromMilliseconds(Math.Clamp(text.Length * MsPerCharacter, MinUtteranceTimeoutMs, MaxUtteranceTimeoutMs));

    public void UpdateSettings(GameAudioSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var previous = _settings;
        _settings = settings;

        // Couper un des deux réglages doit faire taire ce qui est déjà en train
        // de sortir, sinon l'appui sur le bouton reste sans effet audible
        // pendant une phrase entière : le temps qu'on ré-appuie deux fois.
        var justSilenced =
            (previous.VoiceAnnouncementsEnabled && !settings.VoiceAnnouncementsEnabled) ||
            (previous.SpokenNumbersEnabled && !settings.SpokenNumbersEnabled);

        if (justSilenced)
        {
            StopSpeaking();
        }
    }

    /// <summary>
    /// L'ordre compte : le chiffre est le retour de la touche qu'on vient d'appuyer,
    /// il passe donc avant le commentaire, qui lui n'est jamais urgent.
    /// </summary>
    public void Handle(GameSoundEvent gameEvent)
    {
        ArgumentNullException.ThrowIfNull(gameEvent);

        Play(gameEvent);

        switch (gameEvent)
        {
            case GameSoundEvent.ThrowRegistered thrown:
                SpeakNumber(thrown.Dart.BaseValue, thrown.Dart.Multiplier);
                break;

            // Trois fléchettes soldées d'un appui : une seule annonce, et
            // qui dit ce qui vient de se passer plutôt qu'un « raté » seul.
            case GameSoundEvent.TripleMiss:
                SpeakTripleMiss();
                break;
        }

        if (GameAnnouncements.For(gameEvent, _random) is { } announcement)
        {
            Speak(announcement);
        }
    }

    public void Play(GameSoundEvent gameEvent)
    {
        ArgumentNullException.ThrowIfNull(gameEvent);

        if (!_settings.SoundEffectsEnabled || gameEvent.Sound is not { } sound)
        {
            return;
        }

        // Fichier non fourni : l'effet est simplement ignoré.
        var clip = sound.ResourceName();
        if (HasClip(clip))
        {
            PlayDetached(clip);
        }
    }

    /// <summary>
    /// Met l'annonce dans la file du commentateur. Elle sera rejouée contre le réglage au moment
    /// de sortir : une phrase en attente ne survit pas à la coupure des vannes.
    /// </summary>
    public void Speak(Announcement announcement)
    {
        ArgumentNullException.ThrowIfNull(announcement);

        if (!_settings.VoiceAnnouncementsEnabled)
        {
            return;
        }

        Enqueue(new VoiceRequest(announcement, IsNumber: false));
    }

    /// <summary>
    /// Le chiffre part sur sa propre voie, sans passer par la file du commentateur :
    /// c'est un retour de saisie, il doit sortir au moment où le doigt appuie, pas
    /// une seconde plus tard derrière une vanne en cours.
    ///
    /// La synthèse ne sert que de filet quand le clip n'a pas été généré ; elle,
    /// repasse par la file, faute de pouvoir parler par-dessus elle-même.
    /// </summary>
    public void SpeakNumber(int baseValue, int multiplier) =>
        SpeakKeypadFeedback(
            SpokenNumber.ClipName(baseValue, multiplier, _settings.SpokenNumbersLanguage),
            // Filet de sécurité en français uniquement : la synthèse de l'app ne parle
            // qu'en français, l'anglais repose entièrement sur ses clips.
            () => SpokenNumber.Text(baseValue, multiplier));

    public void SpeakTripleMiss() =>
        SpeakKeypadFeedback(
            SpokenNumber.TripleMissClipName(_settings.SpokenNumbersLanguage),
            static () => SpokenNumber.TripleMissText);

    public void StopSpeaking()
    {
        CancellationTokenSource? current;
        lock (_gate)
        {
            // Vide ce qui attend, sinon couper le son laisse la file se déverser après coup.
            _voiceQueue.Clear();
            current = _currentAnnouncement;
        }

        // Le chiffre qui sort déjà finit sa demi-seconde : seul le commentateur se tait.
        try
        {
            current?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // La phrase s'est terminée entre-temps : plus rien à couper.
        }

        try
        {
            _synthesizer.Stop();
        }
        catch (Exception)
        {
            // Un moteur de synthèse en panne ne doit pas faire tomber la partie.
        }
    }

    /// <summary>Fait taire tout le monde et se détache de la synthèse. Le contrôleur ne joue plus rien ensuite.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_released)
            {
                return;
            }

            _released = true;
        }

        _synthesizer.VoiceStatusChanged -= OnVoiceStatusChanged;
        StopSpeaking();

        try
        {
            _soundPlayer.StopAll();
        }
        catch (Exception)
        {
            // Même raison que pour la synthèse.
        }
    }

    private void SpeakKeypadFeedback(string clip, Func<string> fallbackText)
    {
        if (!_settings.SpokenNumbersEnabled)
        {
            return;
        }

        if (HasClip(clip))
        {
            PlayDetached(clip);
            return;
        }

        Enqueue(new VoiceRequest(new Announcement(fallbackText()), IsNumber: true));
    }

    private double Volume => Math.Clamp(_settings.EffectsVolume, 0.0, 1.0);

    private bool IsReleased
    {
        get
        {
            lock (_gate)
            {
                return _released;
            }
        }
    }

    private bool HasClip(string name)
    {
        try
        {
            return _soundPlayer.HasClip(name);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Lance un clip sans attendre sa fin : bruitages et chiffres.</summary>
    private void PlayDetached(string clip)
    {
        if (IsReleased)
        {
            return;
        }

        try
        {
            Observe(_soundPlayer.PlayAsync(clip, Volume, CancellationToken.None));
        }
        catch (Exception)
        {
            // Un clip illisible ne vaut pas mieux qu'un clip absent : silence.
        }
    }

    private void Enqueue(VoiceRequest request)
    {
        lock (_gate)
        {
            if (_released)
            {
                return;
            }

            if (_voiceQueue.Count >= VoiceQueueCapacity)
            {
                _voiceQueue.Dequeue();
            }

            _voiceQueue.Enqueue(request);

            if (_pumping)
            {
                return;
            }

            _pumping = true;
        }

        _ = PumpAsync();
    }

    /// <summary>
    /// Débite les annonces une par une.
    ///
    /// Le commentateur ne parle pas par-dessus lui-même : sans cette file, le bilan
    /// de la volée et l'annonce du joueur suivant, émis coup sur coup, se
    /// chevauchaient.
    /// </summary>
    private async Task PumpAsync()
    {
        while (true)
        {
            VoiceRequest request;
            CancellationTokenSource current;
            lock (_gate)
            {
                if (_voiceQueue.Count == 0)
                {
                    _pumping = false;
                    return;
                }

                request = _voiceQueue.Dequeue();
                current = new CancellationTokenSource();
                _currentAnnouncement = current;
            }

            try
            {
                await PlayAnnouncementAsync(request, current.Token).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Une annonce ratée ne doit pas arrêter la file : on passe à la suivante.
            }
            finally
            {
                lock (_gate)
                {
                    if (ReferenceEquals(_currentAnnouncement, current))
                    {
                        _currentAnnouncement = null;
                    }
                }

                current.Dispose();
            }
        }
    }

    private async Task PlayAnnouncementAsync(VoiceRequest request, CancellationToken cancellationToken)
    {
        var settings = _settings;
        var allowed = request.IsNumber ? settings.SpokenNumbersEnabled : settings.VoiceAnnouncementsEnabled;
        if (!allowed)
        {
            return;
        }

        var clip = request.Announcement.VoiceClipName;
        if (clip is not null && await PlayRecordedClipAsync(clip, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        await SpeakWithSynthesisAsync(request.Announcement, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Joue le clip vocal correspondant s'il a été enregistré, en le résolvant par
    /// nom au moment de l'annonce (comme les bruitages) : les clips arrivent au fur
    /// et à mesure des sessions d'enregistrement, bien après la sortie de l'app.
    /// Attend la fin du clip pour que la file reste réellement séquentielle.
    /// </summary>
    /// <returns>
    /// Vrai si un clip existait : dans ce cas on ne bascule pas sur la synthèse,
    /// pour ne pas énoncer deux fois la même phrase.
    /// </returns>
    private async Task<bool> PlayRecordedClipAsync(string clip, CancellationToken cancellationToken)
    {
        if (!HasClip(clip))
        {
            return false;
        }

        try
        {
            var playing = _soundPlayer.PlayAsync(clip, Volume, cancellationToken);
            Observe(playing);
            await playing.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Lecture échouée ou coupée : le clip existait, on ne redit pas la phrase.
        }

        return true;
    }

    /// <summary>
    /// Parle, puis attend la fin de la phrase.
    ///
    /// Sans cette attente, la file n'était séquentielle que pour les clips : une
    /// phrase synthétisée rendait la main tout de suite et le clip suivant partait
    /// par-dessus. D'où l'impression d'une voix qui change au milieu d'une phrase.
    /// </summary>
    private async Task SpeakWithSynthesisAsync(Announcement announcement, CancellationToken cancellationToken)
    {
        using var utterance = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            var speaking = _synthesizer.SpeakAsync(announcement.Text, announcement.Tone, utterance.Token);
            Observe(speaking);
            await speaking
                .WaitAsync(UtteranceTimeout(announcement.Text), _timeProvider, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Délai dépassé, phrase coupée ou moteur en panne : dans tous les cas la file continue.
        }
        finally
        {
            // Prévient le moteur qu'on n'attend plus cette phrase (sans effet si elle est finie).
            utterance.Cancel();
        }
    }

    private void OnVoiceStatusChanged(object? sender, EventArgs e) =>
        VoiceStatusChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>Une lecture qui échoue après coup ne doit pas remonter en exception non observée.</summary>
    private static void Observe(Task task)
    {
        if (task.IsCompletedSuccessfully)
        {
            return;
        }

        _ = task.ContinueWith(
            static finished => _ = finished.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}
