using Microsoft.Extensions.Time.Testing;
using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.Presentation.Tests.Audio;

public class GameAudioControllerTests
{
    private static readonly GameAudioSettings Everything = new(
        SoundEffectsEnabled: true,
        VoiceAnnouncementsEnabled: true,
        SpokenNumbersEnabled: true);

    private readonly AudioJournal _journal = new();
    private readonly FakeSoundPlayer _player;
    private readonly FakeSpeechSynthesizer _synthesizer;
    private readonly FakeTimeProvider _time = new();

    public GameAudioControllerTests()
    {
        _player = new FakeSoundPlayer(_journal);
        _synthesizer = new FakeSpeechSynthesizer(_journal);
    }

    private GameAudioController Controller(GameAudioSettings? settings = null, int pick = 0) =>
        new(_player, _synthesizer, settings ?? Everything, new FixedRandom(pick), _time);

    private static GameSoundEvent.ThrowRegistered Throw(string player, int baseValue, int multiplier) =>
        new(player, new DartThrowDisplay(baseValue, multiplier));

    // ------------------------------------------------------------ BRUITAGES

    [Fact]
    public void Un_bruitage_dont_le_clip_existe_est_joue_au_volume_regle()
    {
        _player.Clips.Add("sfx_triple");
        var controller = Controller(Everything with { EffectsVolume = 0.6 });

        controller.Play(Throw("Zoé", 20, 3));

        Assert.Equal([("sfx_triple", 0.6)], _player.Played);
    }

    [Fact]
    public void Un_bruitage_sans_fichier_reste_silencieux_sans_erreur_ni_synthese()
    {
        var controller = Controller();

        foreach (var gameEvent in new GameSoundEvent[]
                 {
                     Throw("Zoé", 20, 3),
                     new GameSoundEvent.Bust("Zoé"),
                     new GameSoundEvent.Victory("Zoé"),
                     GameSoundEvent.UndoPerformed.Instance,
                 })
        {
            controller.Play(gameEvent);
        }

        Assert.Empty(_player.Played);
        Assert.Empty(_synthesizer.Spoken);
    }

    [Fact]
    public void Les_bruitages_coupes_ne_sortent_plus()
    {
        _player.HasEveryClip = true;
        var controller = Controller(Everything with { SoundEffectsEnabled = false });

        controller.Play(new GameSoundEvent.Victory("Zoé"));

        Assert.Empty(_player.Played);
    }

    [Fact]
    public void Un_rate_n_a_pas_de_bruitage_meme_si_tous_les_clips_sont_la()
    {
        _player.HasEveryClip = true;
        var controller = Controller();

        controller.Play(Throw("Zoé", 0, 1));
        controller.Play(new GameSoundEvent.TurnFinished("Zoé", 100, WasEmpty: false));

        Assert.Empty(_player.Played);
    }

    [Theory]
    [InlineData(3.0, 1.0)]
    [InlineData(-1.0, 0.0)]
    public void Le_volume_transmis_reste_entre_zero_et_un(double requested, double expected)
    {
        _player.HasEveryClip = true;
        var controller = Controller(Everything with { EffectsVolume = requested });

        controller.Play(new GameSoundEvent.Bust("Zoé"));

        Assert.Equal([("sfx_bust", expected)], _player.Played);
    }

    [Fact]
    public void Deux_bruitages_peuvent_se_superposer()
    {
        _player.HasEveryClip = true;
        _player.HoldPlayback = true;
        var controller = Controller();

        controller.Play(new GameSoundEvent.Eliminated("Zoé"));
        controller.Play(new GameSoundEvent.Victory("Léa"));

        // Le second part alors que le premier n'est pas fini.
        Assert.Equal(["sfx_death", "sfx_victory"], _player.PlayedNames);
    }

    // ------------------------------------------------------ CHIFFRE ÉNONCÉ

    [Fact]
    public void Le_chiffre_dont_le_clip_existe_sort_en_clip_sans_synthese()
    {
        _player.Clips.Add("voice_num_t20");
        var controller = Controller(Everything with { EffectsVolume = 0.5 });

        controller.SpeakNumber(20, 3);

        Assert.Equal([("voice_num_t20", 0.5)], _player.Played);
        Assert.Empty(_synthesizer.Spoken);
    }

    [Fact]
    public void Sans_clip_le_chiffre_est_dit_par_la_synthese_sur_un_ton_neutre()
    {
        var controller = Controller();

        controller.SpeakNumber(20, 3);
        controller.SpeakNumber(25, 2);
        controller.SpeakNumber(0, 1);

        Assert.Empty(_player.Played);
        Assert.Equal(
            [("triple 20", VoiceTone.Normal), ("double bull", VoiceTone.Normal), ("raté", VoiceTone.Normal)],
            _synthesizer.Spoken);
    }

    [Fact]
    public void En_anglais_le_clip_porte_le_prefixe_de_langue()
    {
        _player.Clips.Add("voice_num_en_t20");
        _player.Clips.Add("voice_num_t19");
        var controller = Controller(Everything with { SpokenNumbersLanguage = SpokenNumberLanguage.English });

        controller.SpeakNumber(20, 3);

        Assert.Equal(["voice_num_en_t20"], _player.PlayedNames);
        Assert.Empty(_synthesizer.Spoken);
    }

    [Fact]
    public void En_anglais_sans_clip_le_filet_de_synthese_reste_en_francais()
    {
        // Le clip français existe, mais ce n'est pas la langue demandée : on ne le joue pas.
        _player.Clips.Add("voice_num_t20");
        var controller = Controller(Everything with { SpokenNumbersLanguage = SpokenNumberLanguage.English });

        controller.SpeakNumber(20, 3);

        Assert.Empty(_player.Played);
        Assert.Equal(["triple 20"], _synthesizer.SpokenTexts);
    }

    [Fact]
    public void L_annonce_du_chiffre_coupee_ne_sort_ni_en_clip_ni_en_synthese()
    {
        _player.HasEveryClip = true;
        var controller = Controller(Everything with { SpokenNumbersEnabled = false });

        controller.SpeakNumber(20, 3);
        controller.SpeakTripleMiss();

        Assert.Empty(_player.Played);
        Assert.Empty(_synthesizer.Spoken);
    }

    [Fact]
    public void Le_chiffre_reste_annonce_quand_les_vannes_sont_coupees()
    {
        // Réglages par défaut : vannes coupées, chiffres allumés.
        var controller = new GameAudioController(_player, _synthesizer);

        controller.SpeakNumber(5, 2);

        Assert.Equal(["double 5"], _synthesizer.SpokenTexts);
    }

    [Fact]
    public void La_volee_entiere_ratee_a_son_clip_ou_a_defaut_sa_phrase()
    {
        var controller = Controller();

        controller.SpeakTripleMiss();
        Assert.Equal(["trois merdes"], _synthesizer.SpokenTexts);

        _player.Clips.Add("voice_num_miss3");
        controller.SpeakTripleMiss();
        Assert.Equal(["voice_num_miss3"], _player.PlayedNames);
        Assert.Single(_synthesizer.Spoken);

        _player.Clips.Add("voice_num_en_miss3");
        controller.UpdateSettings(Everything with { SpokenNumbersLanguage = SpokenNumberLanguage.English });
        controller.SpeakTripleMiss();
        Assert.Equal(["voice_num_miss3", "voice_num_en_miss3"], _player.PlayedNames);
    }

    [Fact]
    public void Le_clip_du_chiffre_sort_tout_de_suite_meme_pendant_une_vanne()
    {
        _player.Clips.Add("voice_num_s12");
        _synthesizer.HoldSpeech = true;
        var controller = Controller();

        controller.Speak(new Announcement("Une très longue vanne"));
        controller.SpeakNumber(12, 1);

        // La vanne n'est pas finie, le chiffre est déjà parti : c'est un retour de saisie.
        Assert.Equal(["tts:Une très longue vanne", "clip:voice_num_s12"], _journal.Entries);
    }

    [Fact]
    public async Task Sans_clip_le_chiffre_attend_son_tour_derriere_la_vanne_en_cours()
    {
        _synthesizer.HoldSpeech = true;
        var controller = Controller();

        controller.Speak(new Announcement("Une très longue vanne"));
        controller.SpeakNumber(12, 1);

        // La synthèse ne peut pas parler par-dessus elle-même.
        Assert.Equal(["Une très longue vanne"], _synthesizer.SpokenTexts);

        _synthesizer.Finish();
        await AudioJournal.Eventually(() => _synthesizer.Spoken.Count == 2, "le chiffre après la vanne");
        Assert.Equal(["Une très longue vanne", "12"], _synthesizer.SpokenTexts);
    }

    // -------------------------------------------------------- COMMENTATEUR

    [Fact]
    public void Les_vannes_coupees_par_defaut_ne_sortent_pas()
    {
        _player.HasEveryClip = true;
        var controller = new GameAudioController(_player, _synthesizer);

        controller.Speak(new Announcement("Au tour de Zoé", VoiceTone.Normal, "voice_default_turn_start_1"));

        Assert.Empty(_player.Played);
        Assert.Empty(_synthesizer.Spoken);
    }

    [Fact]
    public void Une_phrase_enregistree_sort_en_clip_et_pas_en_synthese()
    {
        _player.Clips.Add("voice_laura_victory_1");
        var controller = Controller(Everything with { EffectsVolume = 0.7 });

        controller.Speak(new Announcement("Victoire de Laura !", VoiceTone.Shout, "voice_laura_victory_1"));

        Assert.Equal([("voice_laura_victory_1", 0.7)], _player.Played);
        Assert.Empty(_synthesizer.Spoken);
    }

    [Fact]
    public void Une_phrase_sans_clip_est_dite_par_la_synthese_avec_son_intonation()
    {
        var controller = Controller();

        controller.Speak(new Announcement("Victoire de Laura !", VoiceTone.Shout, "voice_laura_victory_1"));
        controller.Speak(new Announcement("Phrase perso"));

        Assert.Empty(_player.Played);
        Assert.Equal(
            [("Victoire de Laura !", VoiceTone.Shout), ("Phrase perso", VoiceTone.Normal)],
            _synthesizer.Spoken);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Un_clip_qui_existe_mais_ne_se_lit_pas_n_est_pas_redit_par_la_synthese(bool failsAfterwards)
    {
        _player.Clips.Add("voice_laura_victory_1");
        _player.PlayFailure = new InvalidOperationException("fichier abîmé");
        _player.FailAsynchronously = failsAfterwards;
        var controller = Controller();

        controller.Speak(new Announcement("Victoire de Laura !", VoiceTone.Shout, "voice_laura_victory_1"));
        controller.Speak(new Announcement("La suite"));

        // Pas de doublon pour la phrase ratée, et la file continue.
        Assert.Equal(["La suite"], _synthesizer.SpokenTexts);
    }

    [Fact]
    public async Task Le_commentateur_ne_parle_pas_par_dessus_lui_meme()
    {
        _player.Clips.Add("voice_laura_bust_1");
        _player.HoldPlayback = true;
        _synthesizer.HoldSpeech = true;
        var controller = Controller();

        controller.Speak(new Announcement("Bilan de la volée"));
        controller.Speak(new Announcement("Même tes bust sont jolis Laura", VoiceTone.Excited, "voice_laura_bust_1"));
        controller.Speak(new Announcement("Au tour de Zoé"));

        Assert.Equal(["tts:Bilan de la volée"], _journal.Entries);

        _synthesizer.Finish();
        await AudioJournal.Eventually(() => _journal.Entries.Count == 2, "le clip après la première phrase");
        Assert.Equal(["tts:Bilan de la volée", "clip:voice_laura_bust_1"], _journal.Entries);

        // Le clip dure : la phrase suivante attend sa fin.
        await Task.Delay(30);
        Assert.Equal(2, _journal.Entries.Count);

        _player.Finish("voice_laura_bust_1");
        await AudioJournal.Eventually(() => _journal.Entries.Count == 3, "la dernière phrase après le clip");
        Assert.Equal(
            ["tts:Bilan de la volée", "clip:voice_laura_bust_1", "tts:Au tour de Zoé"],
            _journal.Entries);
    }

    [Fact]
    public async Task La_file_est_bornee_a_huit_et_perd_les_plus_anciennes()
    {
        _synthesizer.HoldSpeech = true;
        var controller = Controller();

        // La première sort tout de suite ; les dix suivantes s'entassent derrière elle.
        controller.Speak(new Announcement("en cours"));
        for (var i = 1; i <= 10; i++)
        {
            controller.Speak(new Announcement($"vanne {i}"));
        }

        Assert.Equal(8, GameAudioController.VoiceQueueCapacity);

        for (var spoken = 1; spoken <= 8; spoken++)
        {
            _synthesizer.Finish();
            var expectedCount = spoken + 1;
            await AudioJournal.Eventually(() => _synthesizer.Spoken.Count == expectedCount, $"phrase {expectedCount}");
        }

        _synthesizer.Finish();
        await Task.Delay(30);

        // « vanne 1 » et « vanne 2 » ont été sacrifiées : mieux vaut perdre un vieux
        // commentaire que prendre du retard sur la partie.
        Assert.Equal(
            [
                "en cours", "vanne 3", "vanne 4", "vanne 5", "vanne 6",
                "vanne 7", "vanne 8", "vanne 9", "vanne 10",
            ],
            _synthesizer.SpokenTexts);
    }

    [Fact]
    public async Task Une_synthese_en_panne_ne_bloque_pas_la_file()
    {
        _synthesizer.SpeakFailure = new InvalidOperationException("moteur planté");
        var controller = Controller();

        controller.Speak(new Announcement("première"));
        controller.Speak(new Announcement("deuxième"));

        await AudioJournal.Eventually(() => _synthesizer.Spoken.Count == 2, "les deux tentatives");
        Assert.Equal(["première", "deuxième"], _synthesizer.SpokenTexts);
    }

    [Fact]
    public async Task Un_moteur_qui_ne_rappelle_jamais_est_abandonne_apres_le_delai_de_la_phrase()
    {
        _synthesizer.NeverCallsBack = true;
        var controller = Controller();
        var stuck = "Une phrase de trente caractères";

        controller.Speak(new Announcement(stuck));
        controller.Speak(new Announcement("la suivante"));
        Assert.Equal([stuck], _synthesizer.SpokenTexts);

        // Juste avant le délai, on attend encore.
        var timeout = GameAudioController.UtteranceTimeout(stuck);
        _time.Advance(timeout - TimeSpan.FromMilliseconds(1));
        await Task.Delay(30);
        Assert.Equal([stuck], _synthesizer.SpokenTexts);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        await AudioJournal.Eventually(() => _synthesizer.Spoken.Count == 2, "la phrase suivante après le délai");

        Assert.Equal([stuck, "la suivante"], _synthesizer.SpokenTexts);
        // Le moteur est prévenu qu'on n'attend plus la phrase abandonnée.
        Assert.True(_synthesizer.Tokens[0].IsCancellationRequested);
    }

    [Theory]
    [InlineData(0, 1_500)]
    [InlineData(5, 1_500)] // 700 ms calculés, relevés au minimum
    [InlineData(20, 2_800)]
    [InlineData(85, 11_900)]
    [InlineData(86, 12_000)]
    [InlineData(400, 12_000)]
    public void Le_delai_d_une_phrase_suit_sa_longueur_entre_deux_bornes(int length, int expectedMs)
    {
        Assert.Equal(
            TimeSpan.FromMilliseconds(expectedMs),
            GameAudioController.UtteranceTimeout(new string('a', length)));
    }

    // ------------------------------------------------------------- SILENCE

    [Fact]
    public async Task Faire_taire_coupe_le_clip_en_cours_et_vide_la_file()
    {
        _player.Clips.Add("voice_laura_bust_1");
        _player.HoldPlayback = true;
        var controller = Controller();

        controller.Speak(new Announcement("Même tes bust sont jolis Laura", VoiceTone.Excited, "voice_laura_bust_1"));
        controller.Speak(new Announcement("en attente 1"));
        controller.Speak(new Announcement("en attente 2"));

        controller.StopSpeaking();

        Assert.Equal(["voice_laura_bust_1"], _player.Cut);
        Assert.Equal(1, _synthesizer.StopCount);
        await Task.Delay(30);
        // Ce qui attendait ne se déverse pas après coup.
        Assert.Empty(_synthesizer.Spoken);

        // Et le commentateur reparle normalement ensuite.
        _player.HoldPlayback = false;
        controller.Speak(new Announcement("de retour"));
        await AudioJournal.Eventually(() => _synthesizer.Spoken.Count == 1, "la phrase d'après");
        Assert.Equal(["de retour"], _synthesizer.SpokenTexts);
    }

    [Fact]
    public async Task Faire_taire_coupe_la_phrase_de_synthese_en_cours()
    {
        _synthesizer.HoldSpeech = true;
        var controller = Controller();

        controller.Speak(new Announcement("phrase en cours"));
        controller.Speak(new Announcement("en attente"));

        controller.StopSpeaking();

        Assert.True(_synthesizer.Tokens[0].IsCancellationRequested);
        Assert.Equal(1, _synthesizer.StopCount);
        await Task.Delay(30);
        Assert.Equal(["phrase en cours"], _synthesizer.SpokenTexts);
    }

    [Fact]
    public void Faire_taire_ne_coupe_ni_le_chiffre_ni_le_bruitage_qui_sortent_deja()
    {
        _player.HasEveryClip = true;
        _player.HoldPlayback = true;
        var controller = Controller();

        controller.Play(new GameSoundEvent.Victory("Zoé"));
        controller.SpeakNumber(20, 3);
        controller.StopSpeaking();

        // Le chiffre finit sa demi-seconde.
        Assert.Empty(_player.Cut);
        Assert.Equal(0, _player.StopAllCount);
    }

    [Fact]
    public void Faire_taire_alors_que_rien_ne_sort_ne_casse_rien()
    {
        var controller = Controller();

        controller.StopSpeaking();
        controller.StopSpeaking();

        Assert.Equal(2, _synthesizer.StopCount);
    }

    [Fact]
    public async Task Couper_les_vannes_fait_taire_ce_qui_sort_deja()
    {
        _synthesizer.HoldSpeech = true;
        var controller = Controller();
        controller.Speak(new Announcement("phrase en cours"));
        controller.Speak(new Announcement("en attente"));

        controller.UpdateSettings(Everything with { VoiceAnnouncementsEnabled = false });

        Assert.True(_synthesizer.Tokens[0].IsCancellationRequested);
        Assert.Equal(1, _synthesizer.StopCount);
        await Task.Delay(30);
        Assert.Equal(["phrase en cours"], _synthesizer.SpokenTexts);
        Assert.False(controller.Settings.VoiceAnnouncementsEnabled);
    }

    [Fact]
    public void Couper_l_annonce_des_chiffres_fait_taire_aussi()
    {
        var controller = Controller();

        controller.UpdateSettings(Everything with { SpokenNumbersEnabled = false });

        Assert.Equal(1, _synthesizer.StopCount);
    }

    [Fact]
    public void Les_autres_changements_de_reglage_ne_coupent_personne()
    {
        var controller = Controller(new GameAudioSettings(
            SoundEffectsEnabled: true,
            VoiceAnnouncementsEnabled: false,
            SpokenNumbersEnabled: false));

        controller.UpdateSettings(Everything);
        controller.UpdateSettings(Everything with { EffectsVolume = 0.3 });
        controller.UpdateSettings(Everything with { SoundEffectsEnabled = false });
        controller.UpdateSettings(Everything with { SpokenNumbersLanguage = SpokenNumberLanguage.English });

        Assert.Equal(0, _synthesizer.StopCount);
    }

    [Fact]
    public void Un_nouveau_reglage_s_applique_au_son_suivant()
    {
        _player.HasEveryClip = true;
        var controller = Controller(Everything with { EffectsVolume = 1.0 });

        controller.Play(new GameSoundEvent.Bust("Zoé"));
        controller.UpdateSettings(Everything with { EffectsVolume = 0.25 });
        controller.Play(new GameSoundEvent.Bust("Zoé"));
        controller.UpdateSettings(Everything with { SoundEffectsEnabled = false });
        controller.Play(new GameSoundEvent.Bust("Zoé"));

        Assert.Equal([("sfx_bust", 1.0), ("sfx_bust", 0.25)], _player.Played);
    }

    // ---------------------------------------------- UN ÉVÈNEMENT DE BOUT EN BOUT

    [Fact]
    public void Avec_tous_les_clips_un_lancer_sort_dans_l_ordre_bruitage_chiffre_vanne()
    {
        _player.HasEveryClip = true;
        var controller = Controller(pick: 1);

        controller.Handle(Throw("Adrien", 20, 3));

        Assert.Equal(
            ["clip:sfx_triple", "clip:voice_num_t20", "clip:voice_adrien_good_throw_2"],
            _journal.Entries);
        Assert.Empty(_synthesizer.Spoken);
    }

    /// <summary>
    /// La situation des premières semaines : aucun clip de voix, aucun bruitage. La partie doit
    /// se commenter entièrement en synthèse, dans le bon ordre, sans rien d'autre à faire.
    /// </summary>
    [Fact]
    public void Sans_aucun_clip_un_lancer_est_entierement_dit_par_la_synthese()
    {
        var controller = Controller();

        controller.Handle(Throw("Adrien", 20, 3));

        Assert.Empty(_player.Played);
        Assert.Equal(
            [("triple 20", VoiceTone.Normal), ("Sublime ! Du très grand Adrien !", VoiceTone.Shout)],
            _synthesizer.Spoken);
    }

    [Fact]
    public void Sans_aucun_clip_une_partie_entiere_se_deroule_en_synthese_sans_erreur()
    {
        var controller = Controller();
        GameSoundEvent[] game =
        [
            new GameSoundEvent.TurnStarted("Laura"),
            Throw("Laura", 20, 1),
            Throw("Laura", 0, 1),
            Throw("Laura", 25, 2),
            new GameSoundEvent.TurnFinished("Laura", 70, WasEmpty: false),
            new GameSoundEvent.TurnStarted("Zoé", CustomPhrase: "Zoé la terreur"),
            new GameSoundEvent.TripleMiss("Zoé"),
            new GameSoundEvent.TurnFinished("Zoé", 0, WasEmpty: true),
            new GameSoundEvent.Bust("Laura"),
            GameSoundEvent.UndoPerformed.Instance,
            new GameSoundEvent.BecameKiller("Laura"),
            new GameSoundEvent.Eliminated("Zoé"),
            new GameSoundEvent.Victory("Laura"),
        ];

        foreach (var gameEvent in game)
        {
            controller.Handle(gameEvent);
        }

        Assert.Empty(_player.Played);
        Assert.Equal(
            [
                "À toi mon amour, montre leur",
                "20", "Très joli lancer Laura",
                "raté", "Ce n'est pas grave, tu restes la plus forte",
                "double bull", "Magnifique Laura, tu es la meilleure",
                "Beau tour de Laura",
                "Zoé la terreur",
                "trois merdes", "Raté",
                "Tour à vide pour Zoé",
                "Même tes bust sont jolis Laura",
                "Laura devient killer !",
                "Zoé est éliminé",
                "Victoire de Laura ! Évidemment ! Bravo mon amour !",
            ],
            _synthesizer.SpokenTexts);
    }

    [Fact]
    public void Avec_seulement_une_partie_des_clips_chaque_son_prend_le_chemin_qui_existe()
    {
        // Le chiffre est enregistré, pas le bruitage ni la voix de la persona.
        _player.Clips.Add("voice_num_t20");
        var controller = Controller();

        controller.Handle(Throw("Adrien", 20, 3));

        Assert.Equal(["clip:voice_num_t20", "tts:Sublime ! Du très grand Adrien !"], _journal.Entries);
    }

    [Fact]
    public void La_volee_jetee_d_un_coup_s_annonce_une_seule_fois_puis_se_commente()
    {
        _player.HasEveryClip = true;
        var controller = Controller();

        controller.Handle(new GameSoundEvent.TripleMiss("Gabriel"));

        Assert.Equal(["clip:voice_num_miss3", "clip:voice_gabriel_weak_throw_1"], _journal.Entries);
    }

    [Fact]
    public void Le_debut_de_tour_dit_la_phrase_perso_de_la_fiche_en_synthese()
    {
        _player.HasEveryClip = true;
        var controller = Controller();

        controller.Handle(new GameSoundEvent.TurnStarted("Laura", CustomPhrase: "A toi de jouer patronne"));

        // Une phrase perso n'a pas de clip : bruitage, puis synthèse sur un ton neutre.
        Assert.Equal(["clip:sfx_turn_change", "tts:A toi de jouer patronne"], _journal.Entries);
        Assert.Equal([("A toi de jouer patronne", VoiceTone.Normal)], _synthesizer.Spoken);
    }

    [Fact]
    public void Annuler_fait_son_bruit_et_rien_d_autre()
    {
        _player.HasEveryClip = true;
        var controller = Controller();

        controller.Handle(GameSoundEvent.UndoPerformed.Instance);

        Assert.Equal(["clip:sfx_undo"], _journal.Entries);
    }

    [Fact]
    public void Avec_les_reglages_par_defaut_on_entend_le_bruitage_et_le_chiffre_mais_pas_les_vannes()
    {
        _player.HasEveryClip = true;
        var controller = new GameAudioController(_player, _synthesizer);

        controller.Handle(Throw("Adrien", 20, 3));
        controller.Handle(new GameSoundEvent.Victory("Adrien"));

        Assert.Equal(["clip:sfx_triple", "clip:voice_num_t20", "clip:sfx_victory"], _journal.Entries);
        Assert.Equal(new GameAudioSettings(), controller.Settings);
    }

    [Fact]
    public void Tout_coupe_un_evenement_ne_fait_aucun_bruit()
    {
        _player.HasEveryClip = true;
        var controller = Controller(new GameAudioSettings(false, false, false));

        controller.Handle(Throw("Adrien", 20, 3));
        controller.Handle(new GameSoundEvent.TripleMiss("Adrien"));
        controller.Handle(new GameSoundEvent.Victory("Adrien"));

        Assert.Empty(_journal.Entries);
    }

    // ------------------------------------------------------------ ROBUSTESSE

    [Fact]
    public void Un_lecteur_en_panne_vaut_des_clips_absents()
    {
        _player.HasClipFailure = new InvalidOperationException("ressources illisibles");
        var controller = Controller();

        controller.Handle(Throw("Adrien", 20, 3));

        Assert.Empty(_player.Played);
        Assert.Equal(["triple 20", "Sublime ! Du très grand Adrien !"], _synthesizer.SpokenTexts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Un_bruitage_ou_un_chiffre_illisible_reste_silencieux(bool failsAfterwards)
    {
        _player.HasEveryClip = true;
        _player.PlayFailure = new InvalidOperationException("fichier abîmé");
        _player.FailAsynchronously = failsAfterwards;
        var controller = Controller(Everything with { VoiceAnnouncementsEnabled = false });

        controller.Handle(Throw("Adrien", 20, 3));

        Assert.Equal(["sfx_triple", "voice_num_t20"], _player.PlayedNames);
        Assert.Empty(_synthesizer.Spoken);
    }

    // ------------------------------------------------------ VOIX RETENUE

    [Fact]
    public void La_voix_retenue_est_celle_de_la_synthese_et_ses_changements_sont_relayes()
    {
        var controller = Controller();
        var notifications = 0;
        object? sender = null;
        controller.VoiceStatusChanged += (s, _) =>
        {
            notifications++;
            sender = s;
        };

        Assert.Equal(VoiceStatusMessages.Initializing, controller.VoiceStatus);

        _synthesizer.VoiceStatus = VoiceStatusMessages.Selected("Thomas", "fr-FR");

        Assert.Equal("Voix : Thomas (fr-FR)", controller.VoiceStatus);
        Assert.Equal(1, notifications);
        Assert.Same(controller, sender);
    }

    // ------------------------------------------------------------ LIBÉRATION

    [Fact]
    public void Une_fois_libere_le_controleur_se_tait_pour_de_bon()
    {
        _player.HasEveryClip = true;
        _player.HoldPlayback = true;
        var controller = Controller();
        controller.Speak(new Announcement("Victoire de Laura !", VoiceTone.Shout, "voice_laura_victory_1"));

        controller.Dispose();

        Assert.Equal(["voice_laura_victory_1"], _player.Cut);
        Assert.Equal(1, _player.StopAllCount);
        Assert.Equal(1, _synthesizer.StopCount);
        Assert.False(_synthesizer.HasStatusListeners);

        controller.Handle(Throw("Adrien", 20, 3));
        controller.Speak(new Announcement("plus rien"));
        controller.SpeakNumber(20, 3);
        controller.SpeakTripleMiss();

        Assert.Equal(["voice_laura_victory_1"], _player.PlayedNames);
        Assert.Empty(_synthesizer.Spoken);

        // Libérer deux fois ne refait rien.
        controller.Dispose();
        Assert.Equal(1, _player.StopAllCount);
    }

    [Fact]
    public void Le_controleur_muet_accepte_tout_et_ne_fait_rien()
    {
        IGameAudioController controller = NoOpGameAudioController.Instance;
        controller.VoiceStatusChanged += (_, _) => Assert.Fail("le contrôleur muet ne signale rien");

        controller.UpdateSettings(Everything);
        controller.Handle(Throw("Adrien", 20, 3));
        controller.Play(new GameSoundEvent.Victory("Adrien"));
        controller.Speak(new Announcement("rien"));
        controller.SpeakNumber(20, 3);
        controller.SpeakTripleMiss();
        controller.StopSpeaking();
        controller.Dispose();

        Assert.Equal("Son désactivé", controller.VoiceStatus);
    }
}
