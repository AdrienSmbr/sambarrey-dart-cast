using SambarreyDart.Presentation.Audio;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Presentation.Tests.Settings;

public class AppPreferencesTests
{
    [Fact]
    public void Les_valeurs_par_defaut_sont_celles_de_l_ancienne_app()
    {
        var preferences = new AppPreferences(new InMemoryKeyValueStore());

        Assert.Equal(AppThemeMode.System, preferences.ThemeMode);
        Assert.True(preferences.CardAnimationsEnabled);
        Assert.True(preferences.DialogAnimationsEnabled);
        Assert.True(preferences.SoundEffectsEnabled);
        // Les vannes sont coupées tant qu'on ne les demande pas, l'annonce du chiffre non.
        Assert.False(preferences.VoiceAnnouncementsEnabled);
        Assert.True(preferences.SpokenNumbersEnabled);
        Assert.Equal(SpokenNumberLanguage.French, preferences.SpokenNumbersLanguage);
        Assert.Equal(1.0, preferences.EffectsVolume);
        Assert.Null(preferences.LastCastDevice);
    }

    [Fact]
    public void Les_reglages_de_son_par_defaut_sont_ceux_du_controleur()
    {
        var preferences = new AppPreferences(new InMemoryKeyValueStore());

        Assert.Equal(new GameAudioSettings(), preferences.AudioSettings);
    }

    [Fact]
    public void Chaque_reglage_survit_a_un_redemarrage()
    {
        var store = new InMemoryKeyValueStore();
        var preferences = new AppPreferences(store)
        {
            ThemeMode = AppThemeMode.Dark,
            CardAnimationsEnabled = false,
            DialogAnimationsEnabled = false,
            SoundEffectsEnabled = false,
            VoiceAnnouncementsEnabled = true,
            SpokenNumbersEnabled = false,
            SpokenNumbersLanguage = SpokenNumberLanguage.English,
            EffectsVolume = 0.4,
            LastCastDevice = "Salon",
        };

        var reloaded = new AppPreferences(store);

        Assert.Equal(AppThemeMode.Dark, reloaded.ThemeMode);
        Assert.False(reloaded.CardAnimationsEnabled);
        Assert.False(reloaded.DialogAnimationsEnabled);
        Assert.False(reloaded.SoundEffectsEnabled);
        Assert.True(reloaded.VoiceAnnouncementsEnabled);
        Assert.False(reloaded.SpokenNumbersEnabled);
        Assert.Equal(SpokenNumberLanguage.English, reloaded.SpokenNumbersLanguage);
        Assert.Equal(0.4, reloaded.EffectsVolume);
        Assert.Equal("Salon", reloaded.LastCastDevice);
        Assert.Equal(preferences.AudioSettings, reloaded.AudioSettings);
    }

    [Fact]
    public void Les_cles_et_les_noms_stockes_sont_ceux_de_l_ancienne_app()
    {
        var store = new InMemoryKeyValueStore();
        _ = new AppPreferences(store)
        {
            ThemeMode = AppThemeMode.Light,
            CardAnimationsEnabled = false,
            DialogAnimationsEnabled = false,
            SoundEffectsEnabled = false,
            VoiceAnnouncementsEnabled = true,
            SpokenNumbersEnabled = false,
            SpokenNumbersLanguage = SpokenNumberLanguage.English,
            EffectsVolume = 0.5,
        };

        // Écrits en dur : reprendre les constantes ferait bouger l'attendu avec elles.
        Assert.Equal("LIGHT", store.GetString("app_theme_mode"));
        Assert.False(store.GetBool("card_animations", true));
        Assert.False(store.GetBool("dialog_animations", true));
        Assert.False(store.GetBool("sound_effects", true));
        Assert.True(store.GetBool("voice_announcements", false));
        Assert.False(store.GetBool("spoken_numbers", true));
        Assert.Equal("ENGLISH", store.GetString("spoken_numbers_language"));
        Assert.Equal(0.5, store.GetDouble("effects_volume", 1.0));
    }

    [Theory]
    [InlineData(AppThemeMode.System, "SYSTEM")]
    [InlineData(AppThemeMode.Light, "LIGHT")]
    [InlineData(AppThemeMode.Dark, "DARK")]
    public void Le_theme_fait_l_aller_retour_par_son_nom_stocke(AppThemeMode mode, string stored)
    {
        Assert.Equal(stored, mode.StorageName());
        Assert.Equal(mode, AppThemeModeExtensions.ParseAppThemeMode(stored));
    }

    [Fact]
    public void Une_valeur_stockee_inconnue_retombe_sur_le_defaut()
    {
        var store = new InMemoryKeyValueStore();
        store.SetString("app_theme_mode", "ROSE");
        store.SetString("spoken_numbers_language", "KLINGON");

        var preferences = new AppPreferences(store);

        Assert.Equal(AppThemeMode.System, preferences.ThemeMode);
        Assert.Equal(SpokenNumberLanguage.French, preferences.SpokenNumbersLanguage);
    }

    [Theory]
    [InlineData(1.7, 1.0)]
    [InlineData(-0.3, 0.0)]
    [InlineData(0.35, 0.35)]
    public void Le_volume_est_borne_entre_zero_et_un(double requested, double expected)
    {
        var store = new InMemoryKeyValueStore();
        var preferences = new AppPreferences(store) { EffectsVolume = 0.5 };

        preferences.EffectsVolume = requested;

        Assert.Equal(expected, preferences.EffectsVolume);
        Assert.Equal(expected, store.GetDouble("effects_volume", -1));
    }

    [Fact]
    public void Un_volume_stocke_hors_bornes_est_ramene_a_la_lecture()
    {
        var store = new InMemoryKeyValueStore();
        store.SetDouble("effects_volume", 4.0);

        Assert.Equal(1.0, new AppPreferences(store).EffectsVolume);

        store.SetDouble("effects_volume", double.NaN);

        Assert.Equal(1.0, new AppPreferences(store).EffectsVolume);
    }

    [Fact]
    public void Chaque_changement_est_signale_par_le_nom_de_sa_propriete()
    {
        var preferences = new AppPreferences(new InMemoryKeyValueStore());
        var changes = new List<string?>();
        preferences.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        preferences.ThemeMode = AppThemeMode.Dark;
        preferences.CardAnimationsEnabled = false;
        preferences.DialogAnimationsEnabled = false;
        preferences.LastCastDevice = "Salon";

        Assert.Equal(
            [
                nameof(IAppPreferences.ThemeMode),
                nameof(IAppPreferences.CardAnimationsEnabled),
                nameof(IAppPreferences.DialogAnimationsEnabled),
                nameof(IAppPreferences.LastCastDevice),
            ],
            changes);
    }

    [Fact]
    public void Un_reglage_de_son_signale_aussi_le_changement_des_reglages_audio()
    {
        var preferences = new AppPreferences(new InMemoryKeyValueStore());
        var changes = new List<string?>();
        preferences.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        preferences.SoundEffectsEnabled = false;
        preferences.VoiceAnnouncementsEnabled = true;
        preferences.SpokenNumbersEnabled = false;
        preferences.SpokenNumbersLanguage = SpokenNumberLanguage.English;
        preferences.EffectsVolume = 0.2;

        Assert.Equal(
            [
                nameof(IAppPreferences.SoundEffectsEnabled), nameof(IAppPreferences.AudioSettings),
                nameof(IAppPreferences.VoiceAnnouncementsEnabled), nameof(IAppPreferences.AudioSettings),
                nameof(IAppPreferences.SpokenNumbersEnabled), nameof(IAppPreferences.AudioSettings),
                nameof(IAppPreferences.SpokenNumbersLanguage), nameof(IAppPreferences.AudioSettings),
                nameof(IAppPreferences.EffectsVolume), nameof(IAppPreferences.AudioSettings),
            ],
            changes);
        Assert.Equal(
            new GameAudioSettings(false, true, false, SpokenNumberLanguage.English, 0.2),
            preferences.AudioSettings);
    }

    [Fact]
    public void Reecrire_la_meme_valeur_ne_signale_rien()
    {
        var preferences = new AppPreferences(new InMemoryKeyValueStore());
        var changes = 0;
        preferences.PropertyChanged += (_, _) => changes++;

        preferences.ThemeMode = AppThemeMode.System;
        preferences.SoundEffectsEnabled = true;
        preferences.SpokenNumbersLanguage = SpokenNumberLanguage.French;
        preferences.EffectsVolume = 3.0; // borné à 1, la valeur déjà en place
        preferences.LastCastDevice = null;

        Assert.Equal(0, changes);
    }

    [Fact]
    public void Oublier_le_dernier_appareil_cast_efface_la_cle()
    {
        var store = new InMemoryKeyValueStore();
        var preferences = new AppPreferences(store) { LastCastDevice = "Salon" };
        Assert.Equal("Salon", store.GetString("last_cast_device"));

        preferences.LastCastDevice = "  ";

        Assert.Null(preferences.LastCastDevice);
        Assert.False(store.ContainsKey("last_cast_device"));
    }
}
