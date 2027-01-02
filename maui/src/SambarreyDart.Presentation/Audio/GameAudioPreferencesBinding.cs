using System.ComponentModel;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Tient le contrôleur audio à jour avec les réglages de l'utilisateur : les applique à la
/// création, puis à chaque changement. À libérer avec le contrôleur.
/// </summary>
public sealed class GameAudioPreferencesBinding : IDisposable
{
    private readonly IGameAudioController _controller;
    private readonly IAppPreferences _preferences;
    private bool _disposed;

    public GameAudioPreferencesBinding(IGameAudioController controller, IAppPreferences preferences)
    {
        _controller = controller ?? throw new ArgumentNullException(nameof(controller));
        _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));

        _controller.UpdateSettings(_preferences.AudioSettings);
        _preferences.PropertyChanged += OnPreferenceChanged;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _preferences.PropertyChanged -= OnPreferenceChanged;
    }

    private void OnPreferenceChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Un nom vide signale « tout a changé ».
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(IAppPreferences.AudioSettings))
        {
            _controller.UpdateSettings(_preferences.AudioSettings);
        }
    }
}
