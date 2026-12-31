using Microsoft.AspNetCore.Components.WebView.Maui;
using SambarreyDart.App.Services;
using SambarreyDart.Presentation.Settings;
using SambarreyDart.Ui.Components;
using SambarreyDart.Ui.Services;

namespace SambarreyDart.App;

/// <summary>La vue web qui affiche tous les écrans.</summary>
public sealed class MainPage : ContentPage
{
    private static readonly Color LaunchBackground = Color.FromArgb("#0A120F");

    private readonly Navigator _navigator;
    private readonly DialogService _dialogs;
    private readonly IAppPreferences _preferences;
    private Action? _removeLaunchImage;

    public MainPage(IServiceProvider services)
    {
        _navigator = services.GetRequiredService<Navigator>();
        _dialogs = services.GetRequiredService<DialogService>();
        _preferences = services.GetRequiredService<IAppPreferences>();
        BackgroundColor = LaunchBackground;

        var view = new BlazorWebView { HostPage = "wwwroot/index.html", BackgroundColor = LaunchBackground };
        view.RootComponents.Add(new RootComponent
        {
            Selector = "#app",
            ComponentType = typeof(Root),
            Parameters = new Dictionary<string, object?> { [nameof(Root.OnFirstRender)] = (Action)OnFirstRender },
        });
        view.BlazorWebViewInitialized += (_, e) =>
        {
            Diagnostics.Mark("vue web prête");
            Configure(e);
        };
        Content = view;
    }

    protected override bool OnBackButtonPressed()
    {
        if (_dialogs.Current is not null)
        {
            _dialogs.Close(false);
            return true;
        }

        if (_navigator.IsTabVisible) return base.OnBackButtonPressed();
        _ = _navigator.RequestBackAsync();
        return true;
    }

    private void OnFirstRender()
    {
        Diagnostics.FirstRender();
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _removeLaunchImage?.Invoke();
            _removeLaunchImage = null;
#if ANDROID
            UpdateStatusBar();
            _preferences.PropertyChanged += (_, _) => MainThread.BeginInvokeOnMainThread(UpdateStatusBar);
            Application.Current!.RequestedThemeChanged += (_, _) => UpdateStatusBar();
#endif
        });
    }

#if ANDROID
    /// <summary>L'heure et la batterie s'affichent par-dessus l'app : foncées sur le thème clair, claires sinon.</summary>
    private void UpdateStatusBar()
    {
        if (Platform.CurrentActivity?.Window is not { } window) return;
        var isLight = _preferences.ThemeMode == AppThemeMode.Light
            || (_preferences.ThemeMode == AppThemeMode.System && Application.Current?.RequestedTheme == AppTheme.Light);
        if (AndroidX.Core.View.WindowCompat.GetInsetsController(window, window.DecorView) is not { } bars) return;
        bars.AppearanceLightStatusBars = isLight;
        bars.AppearanceLightNavigationBars = isLight;
    }
#endif

    /// <summary>
    /// L'image de lancement reste derrière la vue web jusqu'à ce que la page dessine la même : aucun écran vide
    /// entre les deux.
    /// </summary>
    private void Configure(Microsoft.AspNetCore.Components.WebView.BlazorWebViewInitializedEventArgs e)
    {
#if IOS
        // Page plein écran : aucun rebond ni décalage automatique, chaque écran gère son défilement.
        e.WebView.Opaque = false;
        e.WebView.BackgroundColor = UIKit.UIColor.FromRGB(0x0A, 0x12, 0x0F);
        e.WebView.ScrollView.BackgroundColor = UIKit.UIColor.Clear;
        e.WebView.ScrollView.Bounces = false;
        e.WebView.ScrollView.ScrollEnabled = false;
        e.WebView.ScrollView.ContentInsetAdjustmentBehavior = UIKit.UIScrollViewContentInsetAdjustmentBehavior.Never;
        Diagnostics.Attach(e.WebView);

        var image = new UIKit.UIImageView(UIKit.UIImage.FromBundle("lancement-flechette.png")) { TranslatesAutoresizingMaskIntoConstraints = false };
        e.WebView.InsertSubview(image, 0);
        UIKit.NSLayoutConstraint.ActivateConstraints(
        [
            image.CenterXAnchor.ConstraintEqualTo(e.WebView.CenterXAnchor),
            image.CenterYAnchor.ConstraintEqualTo(e.WebView.CenterYAnchor),
        ]);
        _removeLaunchImage = image.RemoveFromSuperview;
#elif ANDROID
        var view = e.WebView;
        var background = Android.Graphics.Color.Rgb(0x0A, 0x12, 0x0F);
        view.SetBackgroundColor(background);
        var image = view.Resources!.GetIdentifier("lancement_flechette", "drawable", view.Context!.PackageName);
        if (image != 0 && view.Context.GetDrawable(image) is Android.Graphics.Drawables.BitmapDrawable flechette)
        {
            flechette.Gravity = Android.Views.GravityFlags.Center;
            view.SetBackgroundColor(Android.Graphics.Color.Transparent);
            view.Background = new Android.Graphics.Drawables.LayerDrawable(
                [new Android.Graphics.Drawables.ColorDrawable(background), flechette]);
            _removeLaunchImage = () => view.SetBackgroundColor(background);
        }
        // La taille de police du système casserait les mises en page au pixel.
        e.WebView.Settings.TextZoom = 100;
#endif
    }
}
