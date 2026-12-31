using System.Reflection;
using SambarreyDart.Domain.Game;
using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.Presentation.Tests.Audio;

public class PlayerPersonaTests
{
    /// <summary>Prénom sous lequel chaque habitué est inscrit, pour remplir <c>{nom}</c>.</summary>
    private static readonly IReadOnlyDictionary<string, string> RealNames = new Dictionary<string, string>
    {
        ["laura"] = "Laura",
        ["stephane"] = "Stéphane",
        ["stephanie"] = "Stéphanie",
        ["adrien"] = "Adrien",
        ["aymeric"] = "Aymeric",
        ["loris"] = "Loris",
        ["axel"] = "Axel",
        ["gabriel"] = "Gabriel",
    };

    // ------------------------------------------------------- QUI EST QUI

    [Theory]
    [InlineData("Laura", "laura")]
    [InlineData("  laura ", "laura")]
    [InlineData("LAURA", "laura")]
    [InlineData("Stéphane", "stephane")]
    [InlineData("stephane", "stephane")]
    [InlineData("Père", "stephane")]
    [InlineData("Papa", "stephane")]
    [InlineData("Stéphanie", "stephanie")]
    [InlineData("Mère", "stephanie")]
    [InlineData("maman", "stephanie")]
    [InlineData("Adrien", "adrien")]
    [InlineData("Aymeric", "aymeric")]
    [InlineData("Loris", "loris")]
    [InlineData("Axel", "axel")]
    [InlineData("Gabriel", "gabriel")]
    [InlineData("Zoé", "default")]
    [InlineData("", "default")]
    [InlineData("Laura B.", "default")]
    public void Le_prenom_choisit_la_personnalite_sans_tenir_compte_de_la_casse_ni_des_accents(
        string name,
        string expectedKey)
    {
        Assert.Equal(expectedKey, PlayerPersonas.ForName(name).Key);
    }

    [Fact]
    public void Les_habitues_sont_huit_dans_l_ordre_d_ecriture()
    {
        Assert.Equal(
            ["laura", "stephane", "stephanie", "adrien", "aymeric", "loris", "axel", "gabriel"],
            PlayerPersonas.Named().Select(persona => persona.Key));
        Assert.Equal("default", PlayerPersonas.DefaultPersona().Key);
        Assert.Empty(PlayerPersonas.DefaultPersona().Aliases);
        Assert.Same(PlayerPersonas.DefaultPersona(), PlayerPersonas.ForName("un inconnu"));
    }

    [Fact]
    public void Les_jumeaux_sont_annonces_sous_le_prenom_de_l_autre()
    {
        Assert.Equal("Loris", PlayerPersonas.ForName("Aymeric").SpokenName("Aymeric"));
        Assert.Equal("Aymeric", PlayerPersonas.ForName("Loris").SpokenName("Loris"));
        // Les autres gardent leur prénom, tel qu'il est écrit sur leur fiche.
        Assert.Equal("Lolo", PlayerPersonas.ForName("Laura").SpokenName("Lolo"));
        Assert.Equal("Zoé", PlayerPersonas.DefaultPersona().SpokenName("Zoé"));
    }

    // -------------------------------------------------- CHOIX D'UNE PHRASE

    [Fact]
    public void La_phrase_choisie_porte_le_prenom_et_le_nom_du_clip_de_sa_ligne()
    {
        var laura = PlayerPersonas.ForName("Laura");

        var second = laura.Pick(AnnounceMoment.TurnStart, "Laura", random: new FixedRandom(1));

        Assert.Equal(
            new Announcement(
                "Au tour de Laura, la meilleure joueuse de la soirée",
                VoiceTone.Excited,
                "voice_laura_turn_start_2"),
            second);
    }

    [Fact]
    public void Le_clip_est_numerote_a_partir_de_un_dans_l_ordre_des_phrases()
    {
        var laura = PlayerPersonas.ForName("Laura");

        var clips = Enumerable.Range(0, 3)
            .Select(index => laura.Pick(AnnounceMoment.TurnStart, "Laura", random: new FixedRandom(index))!)
            .ToList();

        Assert.Equal(
            ["voice_laura_turn_start_1", "voice_laura_turn_start_2", "voice_laura_turn_start_3"],
            clips.Select(clip => clip.VoiceClipName));
        Assert.Equal("À toi mon amour, montre leur", clips[0].Text);
        Assert.Equal("Allez Laura, tout le monde te regarde", clips[2].Text);
    }

    [Fact]
    public void Le_hasard_finit_par_sortir_toutes_les_phrases_et_rien_d_autre()
    {
        var gabriel = PlayerPersonas.ForName("Gabriel");
        var random = new Random(1234);

        var seen = Enumerable.Range(0, 200)
            .Select(_ => gabriel.Pick(AnnounceMoment.WeakThrow, "Gabriel", random: random)!.VoiceClipName)
            .Distinct()
            .Order()
            .ToList();

        Assert.Equal(
            ["voice_gabriel_weak_throw_1", "voice_gabriel_weak_throw_2", "voice_gabriel_weak_throw_3"],
            seen);
        // Sans hasard fourni, le tirage marche aussi.
        Assert.NotNull(gabriel.Pick(AnnounceMoment.WeakThrow, "Gabriel"));
    }

    [Fact]
    public void Le_prenom_des_jumeaux_est_inverse_dans_la_phrase_mais_pas_dans_le_nom_du_clip()
    {
        var aymeric = PlayerPersonas.ForName("Aymeric");

        var announcement = aymeric.Pick(AnnounceMoment.Victory, "Aymeric", random: new FixedRandom(0));

        Assert.Equal(
            new Announcement("Loris remporte l'étape !", VoiceTone.Shout, "voice_aymeric_victory_1"),
            announcement);
    }

    [Fact]
    public void Une_personnalite_qui_n_a_rien_prevu_ne_dit_rien()
    {
        var laura = PlayerPersonas.ForName("Laura");

        Assert.Empty(laura.PhrasesFor(AnnounceMoment.BecameKiller));
        Assert.Null(laura.Pick(AnnounceMoment.BecameKiller, "Laura"));
        Assert.Null(laura.Pick(AnnounceMoment.GoodTurn, "Laura"));
    }

    [Fact]
    public void Le_repli_generique_garde_le_clip_au_nom_du_joueur()
    {
        // Sans ça, Laura passerait de sa voix enregistrée à la synthèse dès qu'elle devient killer.
        var laura = PlayerPersonas.ForName("Laura");

        var fallback = PlayerPersonas.FallbackFor(laura, AnnounceMoment.BecameKiller, "Laura");

        Assert.Equal(
            new Announcement("Laura devient killer !", VoiceTone.Shout, "voice_laura_became_killer_1"),
            fallback);
    }

    [Fact]
    public void Le_repli_generique_respecte_le_prenom_inverse_des_jumeaux()
    {
        var aymeric = PlayerPersonas.ForName("Aymeric");

        var fallback = PlayerPersonas.FallbackFor(aymeric, AnnounceMoment.Bust, "Aymeric");

        Assert.Equal(
            new Announcement("Bust pour Loris", VoiceTone.Disappointed, "voice_aymeric_bust_1"),
            fallback);
    }

    [Fact]
    public void Le_commentateur_par_defaut_reste_factuel_et_se_tait_sur_un_lancer_quelconque()
    {
        var persona = PlayerPersonas.DefaultPersona();

        Assert.Equal(
            new Announcement("Au tour de Zoé", VoiceTone.Normal, "voice_default_turn_start_1"),
            persona.Pick(AnnounceMoment.TurnStart, "Zoé", random: new FixedRandom(0)));
        Assert.Equal(
            new Announcement("Zoé, à toi de jouer", VoiceTone.Normal, "voice_default_turn_start_2"),
            persona.Pick(AnnounceMoment.TurnStart, "Zoé", random: new FixedRandom(1)));
        Assert.Null(persona.Pick(AnnounceMoment.NormalThrow, "Zoé"));
        Assert.Null(persona.Pick(AnnounceMoment.BadTurn, "Zoé"));
        Assert.Null(PlayerPersonas.FallbackFor(persona, AnnounceMoment.NormalThrow, "Zoé"));
    }

    [Fact]
    public void Le_segment_du_moment_dans_le_nom_du_clip_est_son_nom_en_minuscules()
    {
        Assert.Equal(Enum.GetValues<AnnounceMoment>(), AnnounceMomentExtensions.All);
        Assert.Equal(
            [
                "turn_start", "good_throw", "normal_throw", "weak_throw", "good_turn", "bad_turn",
                "empty_turn", "bust", "victory", "eliminated", "became_killer",
            ],
            AnnounceMomentExtensions.All.Select(moment => moment.ClipSegment()));
        Assert.Equal("voice_axel_empty_turn_2", PlayerPersona.ClipName("axel", AnnounceMoment.EmptyTurn, 2));
    }

    // ------------------------------------------------- LA BANQUE DE PHRASES

    [Fact]
    public void La_banque_compte_147_phrases_ecrites()
    {
        var personas = PlayerPersonas.Named().Append(PlayerPersonas.DefaultPersona());

        var total = personas.Sum(persona =>
            AnnounceMomentExtensions.All.Sum(moment => persona.PhrasesFor(moment).Count));

        Assert.Equal(147, total);
        Assert.Equal(
            11,
            AnnounceMomentExtensions.All.Sum(moment => PlayerPersonas.DefaultPersona().PhrasesFor(moment).Count));
    }

    /// <summary>
    /// La banque entière, ligne à ligne, contre le script d'enregistrement des voix
    /// (docs/enregistrement-voix.md) : 151 clips pour les huit habitués, chacun avec son nom de
    /// fichier, son intonation et son texte exact, repli générique compris. C'est ce qui
    /// garantit qu'un clip enregistré dira bien la phrase que la synthèse aurait dite.
    /// </summary>
    [Fact]
    public void Les_151_clips_des_habitues_sont_ceux_du_script_d_enregistrement()
    {
        var expected = ReadGolden();
        Assert.Equal(151, expected.Count);

        var actual = new List<string>();
        foreach (var persona in PlayerPersonas.Named())
        {
            var realName = RealNames[persona.Key];
            foreach (var moment in AnnounceMomentExtensions.All)
            {
                var own = persona.PhrasesFor(moment);
                var phrases = own.Count > 0 ? own : PlayerPersonas.DefaultPersona().PhrasesFor(moment);
                for (var index = 0; index < phrases.Count; index++)
                {
                    // Passe par le vrai tirage, pour vérifier aussi le remplacement du prénom.
                    var picked = own.Count > 0
                        ? persona.Pick(moment, realName, random: new FixedRandom(index))
                        : PlayerPersonas.FallbackFor(persona, moment, realName, new FixedRandom(index));
                    Assert.NotNull(picked);
                    actual.Add($"{picked.VoiceClipName}|{picked.Tone}|{picked.Text}");
                }
            }
        }

        Assert.Equal(expected.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
        Assert.Equal(151, actual.Distinct().Count());
    }

    [Fact]
    public void Aucune_phrase_ne_garde_de_prenom_a_remplacer_une_fois_choisie()
    {
        foreach (var persona in PlayerPersonas.Named().Append(PlayerPersonas.DefaultPersona()))
        {
            foreach (var moment in AnnounceMomentExtensions.All)
            {
                for (var index = 0; index < persona.PhrasesFor(moment).Count; index++)
                {
                    var picked = persona.Pick(moment, "Camille", random: new FixedRandom(index));

                    Assert.NotNull(picked);
                    Assert.DoesNotContain("{", picked.Text);
                    Assert.False(string.IsNullOrWhiteSpace(picked.Text));
                }
            }
        }
    }

    // ------------------------------------------- PHRASE D'UN ÉVÈNEMENT DE JEU

    [Fact]
    public void La_phrase_perso_de_la_fiche_passe_avant_la_personnalite()
    {
        var gameEvent = new GameSoundEvent.TurnStarted("Laura", CustomPhrase: "A toi de jouer patronne");

        var announcement = GameAnnouncements.For(gameEvent);

        // Ton neutre et aucun clip : cette phrase-là n'existe qu'en synthèse.
        Assert.Equal(new Announcement("A toi de jouer patronne"), announcement);
    }

    [Fact]
    public void Sans_phrase_perso_c_est_la_personnalite_du_prenom_qui_parle()
    {
        var gameEvent = new GameSoundEvent.ThrowRegistered("Adrien", new DartThrowDisplay(20, 3));

        var announcement = GameAnnouncements.For(gameEvent, new FixedRandom(0));

        Assert.Equal(
            new Announcement("Sublime ! Du très grand Adrien !", VoiceTone.Shout, "voice_adrien_good_throw_1"),
            announcement);
    }

    [Fact]
    public void Quand_la_personnalite_n_a_rien_prevu_le_commentaire_generique_prend_le_relais()
    {
        var announcement = GameAnnouncements.For(new GameSoundEvent.BecameKiller("Axel"));

        Assert.Equal(
            new Announcement("Axel devient killer !", VoiceTone.Shout, "voice_axel_became_killer_1"),
            announcement);
    }

    [Fact]
    public void Un_joueur_de_passage_a_droit_au_commentaire_generique()
    {
        var announcement = GameAnnouncements.For(new GameSoundEvent.Victory("Zoé"));

        Assert.Equal(
            new Announcement("Zoé remporte la partie !", VoiceTone.Shout, "voice_default_victory_1"),
            announcement);
    }

    [Fact]
    public void Certains_evenements_ne_se_commentent_pas()
    {
        // Annuler n'a pas de moment ; un lancer quelconque d'un joueur de passage n'a pas de phrase.
        Assert.Null(GameAnnouncements.For(GameSoundEvent.UndoPerformed.Instance));
        Assert.Null(GameAnnouncements.For(
            new GameSoundEvent.ThrowRegistered("Zoé", new DartThrowDisplay(5, 1))));
        Assert.Null(GameAnnouncements.For(new GameSoundEvent.TurnFinished("Zoé", Scored: 45, WasEmpty: false)));
    }

    private static List<string> ReadGolden()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PersonaClips.golden.txt");
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
    }
}
