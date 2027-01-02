using SambarreyDart.Presentation.Audio;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Presentation.Tests.Audio;

public class GameAudioPreferencesBindingTests
{
    private readonly AudioJournal _journal = new();
    private readonly FakeSoundPlayer _player;
    private readonly FakeSpeechSynthesizer _synthesizer;
    private readonly AppPreferences _preferences = new(new InMemoryKeyValueStore());

    public GameAudioPreferencesBindingTests()
    {
        _player = new FakeSoundPlayer(_journal) { HasEveryClip = true };
        _synthesizer = new FakeSpeechSynthesizer(_journal);
    }

    [Fact]
    public void Les_reglages_enregistres_sont_appliques_des_la_liaison()
    {
        _preferences.VoiceAnnouncementsEnabled = true;
        _preferences.EffectsVolume = 0.4;
        var controller = new GameAudioController(_player, _synthesizer);

        using var binding = new GameAudioPreferencesBinding(controller, _preferences);

        Assert.Equal(_preferences.AudioSettings, controller.Settings);
        Assert.True(controller.Settings.VoiceAnnouncementsEnabled);
        Assert.Equal(0.4, controller.Settings.EffectsVolume);
    }

    [Fact]
    public void Chaque_changement_de_reglage_de_son_arrive_au_controleur()
    {
        var controller = new GameAudioController(_player, _synthesizer);
        using var binding = new GameAudioPreferencesBinding(controller, _preferences);

        _preferences.SoundEffectsEnabled = false;
        controller.Play(new GameSoundEvent.Victory("Zoé"));
        Assert.Empty(_player.Played);

        _preferences.SoundEffectsEnabled = true;
        _preferences.EffectsVolume = 0.3;
        _preferences.SpokenNumbersLanguage = SpokenNumberLanguage.English;
        controller.Play(new GameSoundEvent.Victory("Zoé"));
        controller.SpeakNumber(20, 3);

        Assert.Equal([("sfx_victory", 0.3), ("voice_num_en_t20", 0.3)], _player.Played);
    }

    [Fact]
    public void Couper_l_annonce_des_chiffres_dans_les_reglages_fait_taire_le_controleur()
    {
        var controller = new GameAudioController(_player, _synthesizer);
        using var binding = new GameAudioPreferencesBinding(controller, _preferences);

        _preferences.SpokenNumbersEnabled = false;

        Assert.Equal(1, _synthesizer.StopCount);
    }

    [Fact]
    public void Un_reglage_sans_rapport_avec_le_son_ne_derange_pas_le_controleur()
    {
        var controller = new GameAudioController(_player, _synthesizer);
        using var binding = new GameAudioPreferencesBinding(controller, _preferences);
        var before = controller.Settings;

        _preferences.ThemeMode = AppThemeMode.Dark;
        _preferences.CardAnimationsEnabled = false;

        Assert.Same(before, controller.Settings);
    }

    [Fact]
    public void Une_fois_la_liaison_liberee_les_changements_ne_passent_plus()
    {
        var controller = new GameAudioController(_player, _synthesizer);
        var binding = new GameAudioPreferencesBinding(controller, _preferences);

        binding.Dispose();
        binding.Dispose();
        _preferences.SoundEffectsEnabled = false;

        Assert.True(controller.Settings.SoundEffectsEnabled);
    }
}
