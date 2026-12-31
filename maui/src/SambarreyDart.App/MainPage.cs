using Microsoft.AspNetCore.Components.WebView.Maui;
using SambarreyDart.App.Services;
using SambarreyDart.Ui.Components;
using SambarreyDart.Ui.Services;

namespace SambarreyDart.App;

/// <summary>La vue web qui affiche tous les écrans.</summary>
public sealed class MainPage : ContentPage
{
    private static readonly Color LaunchBackground = Color.FromArgb("#0A120F");

    private readonly Navigator _navigator;
    private Action? _removeLaunchImage;

    public MainPage(IServiceProvider services)
    {
        _navigator = services.GetRequiredService<Navigator>();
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
        if (_navigator.IsTabVisible) return base.OnBackButtonPressed();
        _ = _navigator.GoBackAsync();
        return true;
    }

    private void OnFirstRender()
    {
        Diagnostics.FirstRender();
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _removeLaunchImage?.Invoke();
            _removeLaunchImage = null;
        });
    }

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
