using Android.App;
using Android.Content.PM;
using Android.OS;

namespace SambarreyDart.App;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    private const int TabletMinWidth = 600;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        // La tablette est la table de marque, toujours en paysage ; le téléphone tourne librement.
        RequestedOrientation = Resources?.Configuration?.SmallestScreenWidthDp >= TabletMinWidth
            ? ScreenOrientation.SensorLandscape
            : ScreenOrientation.Unspecified;
    }
}
