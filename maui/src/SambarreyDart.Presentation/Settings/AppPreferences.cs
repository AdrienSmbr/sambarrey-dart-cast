using System.ComponentModel;
using System.Runtime.CompilerServices;
using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.Presentation.Settings;

/// <summary>
/// Réglages persistants de l'application, au-dessus d'un <see cref="IKeyValueStore"/>.
/// Les valeurs sont lues une fois à la construction puis servies depuis la mémoire :
/// elles sont consultées à chaque lancer, bien plus souvent qu'elles ne changent.
/// </summary>
public sealed class AppPreferences : IAppPreferences
{
    /// <summary>Clés de stockage : celles de l'ancienne app, plus celles propres à cette version.</summary>
    public static class Keys
    {
        public const string ThemeMode = "app_theme_mode";
        public const string CardAnimations = "card_animations";
        public const string DialogAnimations = "dialog_animations";
        public const string SoundEffects = "sound_effects";
        public const string VoiceAnnouncements = "voice_announcements";
        public const string SpokenNumbers = "spoken_numbers";
        public const string SpokenNumbersLanguage = "spoken_numbers_language";
        public const string EffectsVolume = "effects_volume";
        public const string LastCastDevice = "last_cast_device";
    }

    private readonly IKeyValueStore _store;

    private AppThemeMode _themeMode;
    private bool _cardAnimationsEnabled;
    private bool _dialogAnimationsEnabled;
    private bool _soundEffectsEnabled;
    private bool _voiceAnnouncementsEnabled;
    private bool _spokenNumbersEnabled;
    private SpokenNumberLanguage _spokenNumbersLanguage;
    private double _effectsVolume;
    private string? _lastCastDevice;

    public AppPreferences(IKeyValueStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));

        _themeMode = AppThemeModeExtensions.ParseAppThemeMode(store.GetString(Keys.ThemeMode));
        _cardAnimationsEnabled = store.GetBool(Keys.CardAnimations, true);
        _dialogAnimationsEnabled = store.GetBool(Keys.DialogAnimations, true);
        _soundEffectsEnabled = store.GetBool(Keys.SoundEffects, true);
        _voiceAnnouncementsEnabled = store.GetBool(Keys.VoiceAnnouncements, false);
        _spokenNumbersEnabled = store.GetBool(Keys.SpokenNumbers, true);
        _spokenNumbersLanguage =
            SpokenNumberLanguageExtensions.ParseSpokenNumberLanguage(store.GetString(Keys.SpokenNumbersLanguage));
        _effectsVolume = ClampVolume(store.GetDouble(Keys.EffectsVolume, 1.0));
        _lastCastDevice = store.GetString(Keys.LastCastDevice);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public AppThemeMode ThemeMode
    {
        get => _themeMode;
        set
        {
            if (_themeMode == value)
            {
                return;
            }

            _themeMode = value;
            _store.SetString(Keys.ThemeMode, value.StorageName());
            OnPropertyChanged();
        }
    }

    public bool CardAnimationsEnabled
    {
        get => _cardAnimationsEnabled;
        set => SetBool(ref _cardAnimationsEnabled, value, Keys.CardAnimations);
    }

    public bool DialogAnimationsEnabled
    {
        get => _dialogAnimationsEnabled;
        set => SetBool(ref _dialogAnimationsEnabled, value, Keys.DialogAnimations);
    }

    public bool SoundEffectsEnabled
    {
        get => _soundEffectsEnabled;
        set => SetAudioBool(ref _soundEffectsEnabled, value, Keys.SoundEffects);
    }

    public bool VoiceAnnouncementsEnabled
    {
        get => _voiceAnnouncementsEnabled;
        set => SetAudioBool(ref _voiceAnnouncementsEnabled, value, Keys.VoiceAnnouncements);
    }

    public bool SpokenNumbersEnabled
    {
        get => _spokenNumbersEnabled;
        set => SetAudioBool(ref _spokenNumbersEnabled, value, Keys.SpokenNumbers);
    }

    public SpokenNumberLanguage SpokenNumbersLanguage
    {
        get => _spokenNumbersLanguage;
        set
        {
            if (_spokenNumbersLanguage == value)
            {
                return;
            }

            _spokenNumbersLanguage = value;
            _store.SetString(Keys.SpokenNumbersLanguage, value.StorageName());
            OnPropertyChanged();
            OnPropertyChanged(nameof(AudioSettings));
        }
    }

    public double EffectsVolume
    {
        get => _effectsVolume;
        set
        {
            var clamped = ClampVolume(value);
            if (_effectsVolume.Equals(clamped))
            {
                return;
            }

            _effectsVolume = clamped;
            _store.SetDouble(Keys.EffectsVolume, clamped);
            OnPropertyChanged();
            OnPropertyChanged(nameof(AudioSettings));
        }
    }

    public string? LastCastDevice
    {
        get => _lastCastDevice;
        set
        {
            // Une chaîne vide ne désigne aucun appareil : on la range comme une absence.
            var normalized = string.IsNullOrWhiteSpace(value) ? null : value;
            if (string.Equals(_lastCastDevice, normalized, StringComparison.Ordinal))
            {
                return;
            }

            _lastCastDevice = normalized;
            _store.SetString(Keys.LastCastDevice, normalized);
            OnPropertyChanged();
        }
    }

    public GameAudioSettings AudioSettings => new(
        SoundEffectsEnabled: _soundEffectsEnabled,
        VoiceAnnouncementsEnabled: _voiceAnnouncementsEnabled,
        SpokenNumbersEnabled: _spokenNumbersEnabled,
        SpokenNumbersLanguage: _spokenNumbersLanguage,
        EffectsVolume: _effectsVolume);

    /// <summary>Un volume illisible (NaN) vaut le volume par défaut plutôt qu'un silence inexpliqué.</summary>
    private static double ClampVolume(double volume) =>
        double.IsNaN(volume) ? 1.0 : Math.Clamp(volume, 0.0, 1.0);

    private void SetBool(ref bool field, bool value, string key, [CallerMemberName] string? propertyName = null)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        _store.SetBool(key, value);
        OnPropertyChanged(propertyName);
    }

    private void SetAudioBool(ref bool field, bool value, string key, [CallerMemberName] string? propertyName = null)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        _store.SetBool(key, value);
        OnPropertyChanged(propertyName);
        OnPropertyChanged(nameof(AudioSettings));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
