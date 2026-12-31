using System.ComponentModel;
using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.Presentation.Settings;

/// <summary>
/// Réglages persistants de l'application (thème, animations, son). Chaque écriture est enregistrée
/// tout de suite et signalée par <see cref="INotifyPropertyChanged.PropertyChanged"/>, avec le nom
/// de la propriété modifiée.
/// </summary>
public interface IAppPreferences : INotifyPropertyChanged
{
    /// <summary>Thème clair, sombre ou celui du système. Par défaut : système.</summary>
    AppThemeMode ThemeMode { get; set; }

    /// <summary>Animations des cartes de joueur. Par défaut : activées.</summary>
    bool CardAnimationsEnabled { get; set; }

    /// <summary>Animations des dialogues. Par défaut : activées.</summary>
    bool DialogAnimationsEnabled { get; set; }

    /// <summary>Bruitages. Par défaut : activés.</summary>
    bool SoundEffectsEnabled { get; set; }

    /// <summary>Vannes du commentateur (personas). Par défaut : coupées.</summary>
    bool VoiceAnnouncementsEnabled { get; set; }

    /// <summary>Énoncé du chiffre tapé. Séparé des vannes des personas, qu'on coupe souvent. Par défaut : activé.</summary>
    bool SpokenNumbersEnabled { get; set; }

    /// <summary>Langue de l'annonce du chiffre. Par défaut : français.</summary>
    SpokenNumberLanguage SpokenNumbersLanguage { get; set; }

    /// <summary>Volume des effets, borné entre 0 et 1. Par défaut : 1.</summary>
    double EffectsVolume { get; set; }

    /// <summary>Dernier appareil Cast utilisé, pour le reproposer ; <c>null</c> si aucun.</summary>
    string? LastCastDevice { get; set; }

    /// <summary>Les réglages de son, regroupés tels que le contrôleur audio les attend.</summary>
    GameAudioSettings AudioSettings { get; }
}
