using SambarreyDart.Cast;
using SambarreyDart.Presentation.Scoreboard;
#if ANDROID
using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;
#endif

namespace SambarreyDart.App;

/// <summary>Une seule page, vivante du lancement à la fermeture. Pas de Shell : il plante sous iOS 12.</summary>
public sealed class App : Microsoft.Maui.Controls.Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services)
    {
        _services = services;
#if ANDROID
        // Par défaut, MAUI laisse le clavier recouvrir la page ; sa hauteur est gérée par MainPage.
        On<Microsoft.Maui.Controls.PlatformConfiguration.Android>().UseWindowSoftInputModeAdjust(WindowSoftInputModeAdjust.Resize);
#endif
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // Une partie se joue sans toucher l'écran entre deux volées : il ne doit pas s'éteindre.
        DeviceDisplay.Current.KeepScreenOn = true;

        var window = new Window(new MainPage(_services)) { Title = "Sambarrey Dart" };
        window.Resumed += (_, _) => ReconnectTv();
        return window;
    }

    /// <summary>L'appareil coupe la liaison en veille : on la reprend au retour si elle a été perdue.</summary>
    private void ReconnectTv()
    {
        var tv = _services.GetRequiredService<ICastScoreboard>();
        if (tv.State == CastConnectionState.Error && tv.LastDevice is { } device) _ = tv.ConnectAsync(device);
    }
}
