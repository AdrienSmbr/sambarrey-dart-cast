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

    public MainPage(IServiceProvider services)
    {
        _navigator = services.GetRequiredService<Navigator>();
        BackgroundColor = LaunchBackground;

        var view = new BlazorWebView { HostPage = "wwwroot/index.html", BackgroundColor = LaunchBackground };
        view.RootComponents.Add(new RootComponent
        {
            Selector = "#app",
            ComponentType = typeof(Root),
            Parameters = new Dictionary<string, object?> { [nameof(Root.OnFirstRender)] = (Action)Diagnostics.FirstRender },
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

    private static void Configure(Microsoft.AspNetCore.Components.WebView.BlazorWebViewInitializedEventArgs e)
    {
#if IOS
        // Page plein écran : aucun rebond ni décalage automatique, chaque écran gère son défilement.
        e.WebView.Opaque = false;
        e.WebView.BackgroundColor = UIKit.UIColor.FromRGB(0x0A, 0x12, 0x0F);
        e.WebView.ScrollView.Bounces = false;
        e.WebView.ScrollView.ScrollEnabled = false;
        e.WebView.ScrollView.ContentInsetAdjustmentBehavior = UIKit.UIScrollViewContentInsetAdjustmentBehavior.Never;
        Diagnostics.Attach(e.WebView);
#elif ANDROID
        e.WebView.SetBackgroundColor(Android.Graphics.Color.Rgb(0x0A, 0x12, 0x0F));
        // La taille de police du système casserait les mises en page au pixel.
        e.WebView.Settings.TextZoom = 100;
#endif
    }
}
