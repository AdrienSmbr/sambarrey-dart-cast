using SambarreyDart.Cast;
using SambarreyDart.Presentation.Scoreboard;

namespace SambarreyDart.App;

/// <summary>Une seule page, vivante du lancement à la fermeture. Pas de Shell : il plante sous iOS 12.</summary>
public sealed class App(IServiceProvider services) : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        // Une partie se joue sans toucher l'écran entre deux volées : il ne doit pas s'éteindre.
        DeviceDisplay.Current.KeepScreenOn = true;

        var window = new Window(new MainPage(services)) { Title = "Sambarrey Dart" };
        window.Resumed += (_, _) => ReconnectTv();
        return window;
    }

    /// <summary>L'appareil coupe la liaison en veille : on la reprend au retour si elle a été perdue.</summary>
    private void ReconnectTv()
    {
        var tv = services.GetRequiredService<ICastScoreboard>();
        if (tv.State == CastConnectionState.Error && tv.LastDevice is { } device) _ = tv.ConnectAsync(device);
    }
}
