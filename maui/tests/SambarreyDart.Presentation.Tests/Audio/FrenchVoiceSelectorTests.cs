using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.Presentation.Tests.Audio;

public class FrenchVoiceSelectorTests
{
    [Theory]
    [InlineData("fr")]
    [InlineData("fr-FR")]
    [InlineData("fr_FR")]
    [InlineData("FR-ca")]
    [InlineData("fra")]
    [InlineData("fra-FRA")]
    [InlineData("fre")]
    [InlineData(" fr-FR ")]
    public void Le_francais_est_reconnu_quel_que_soit_le_code_du_moteur(string language)
    {
        Assert.True(FrenchVoiceSelector.IsFrench(language));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("eng")]
    [InlineData("frr")] // frison septentrional
    [InlineData("")]
    [InlineData(null)]
    public void Les_autres_langues_sont_ecartees(string? language)
    {
        Assert.False(FrenchVoiceSelector.IsFrench(language));
    }

    [Fact]
    public void Sans_voix_francaise_on_ne_retient_rien()
    {
        Assert.Null(FrenchVoiceSelector.SelectBest([]));
        Assert.Null(FrenchVoiceSelector.SelectBest([new SpeechVoice("Daniel", "en-GB", Quality: 400)]));
    }

    [Fact]
    public void La_meilleure_qualite_l_emporte_et_a_egalite_la_premiere_du_moteur()
    {
        var voices = new[]
        {
            new SpeechVoice("fr-basse", "fr-FR", Quality: 200),
            new SpeechVoice("fr-haute-1", "fr-FR", Quality: 400),
            new SpeechVoice("fr-haute-2", "fr-FR", Quality: 400),
            new SpeechVoice("en-parfaite", "en-US", Quality: 500),
        };

        Assert.Equal("fr-haute-1", FrenchVoiceSelector.SelectBest(voices)?.Name);
    }

    [Fact]
    public void Une_voix_explicitement_feminine_est_ecartee_meme_si_elle_est_meilleure()
    {
        var voices = new[]
        {
            new SpeechVoice("fr-fr-x-vlf#female_1-local", "fr-FR", Quality: 500),
            new SpeechVoice("fr-fr-x-frd-local", "fr-FR", Quality: 300),
            new SpeechVoice("Voix de Femme", "fr-FR", Quality: 500),
        };

        Assert.Equal("fr-fr-x-frd-local", FrenchVoiceSelector.SelectBest(voices)?.Name);
    }

    [Fact]
    public void Si_toutes_les_voix_sont_feminines_on_les_reprend_toutes()
    {
        var voices = new[]
        {
            new SpeechVoice("fr#female_1", "fr-FR", Quality: 300),
            new SpeechVoice("fr#female_2", "fr-FR", Quality: 400),
        };

        Assert.Equal("fr#female_2", FrenchVoiceSelector.SelectBest(voices)?.Name);
    }

    [Fact]
    public void Une_voix_reseau_n_est_retenue_que_faute_de_mieux()
    {
        var voices = new[]
        {
            new SpeechVoice("fr-reseau", "fr-FR", Quality: 500, RequiresNetwork: true),
            new SpeechVoice("fr-locale", "fr-FR", Quality: 300),
        };

        Assert.Equal("fr-locale", FrenchVoiceSelector.SelectBest(voices)?.Name);
        Assert.Equal("fr-reseau", FrenchVoiceSelector.SelectBest(voices[..1])?.Name);
    }

    [Fact]
    public void Une_voix_non_installee_n_existe_pas()
    {
        var voices = new[]
        {
            new SpeechVoice("fr-a-telecharger", "fr-FR", Quality: 500, IsInstalled: false),
            new SpeechVoice("fr-presente", "fra", Quality: 100),
        };

        Assert.Equal("fr-presente", FrenchVoiceSelector.SelectBest(voices)?.Name);
        Assert.Null(FrenchVoiceSelector.SelectBest(voices[..1]));
    }

    [Fact]
    public void Le_choix_est_retente_quelques_fois_avant_de_renoncer()
    {
        Assert.Equal(5, FrenchVoiceSelector.MaxSelectionAttempts);
        Assert.Equal(400, FrenchVoiceSelector.SelectionRetryDelayMs);
    }

    [Fact]
    public void Les_textes_d_etat_sont_ceux_de_l_ancienne_app()
    {
        Assert.Equal("Synthèse vocale en cours d'initialisation…", VoiceStatusMessages.Initializing);
        Assert.Equal("Synthèse vocale indisponible sur cet appareil", VoiceStatusMessages.Unavailable);
        Assert.Equal(
            "Aucune voix française installée : annonces synthétiques coupées",
            VoiceStatusMessages.NoFrenchVoiceInstalled);
        Assert.Equal(
            "Aucune voix française trouvée : annonces synthétiques coupées",
            VoiceStatusMessages.NoFrenchVoiceFound);
        Assert.Equal("Son désactivé", VoiceStatusMessages.SoundDisabled);
        Assert.Equal("Voix : Thomas (fr-FR)", VoiceStatusMessages.Selected(new SpeechVoice("Thomas", "fr-FR")));
    }
}
