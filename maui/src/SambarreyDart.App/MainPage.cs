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
    private readonly IAppPreferences _preferences;
    private Action? _removeLaunchImage;

    public MainPage(IServiceProvider services)
    {
        _navigator = services.GetRequiredService<Navigator>();
        _preferences = services.GetRequiredService<IAppPreferences>();
        BackgroundColor = LaunchBackground;
        _navigator.Changed += () => Diagnostics.Write("ÉCRAN : " + _navigator.Current.Route);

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

    /// <summary>Sur un onglet sans rien d'ouvert, le bouton retour quitte l'app.</summary>
    protected override bool OnBackButtonPressed() => _navigator.RequestBack() || base.OnBackButtonPressed();

    private void OnFirstRender()
    {
        Diagnostics.FirstRender();
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _removeLaunchImage?.Invoke();
            _removeLaunchImage = null;
#if ANDROID
            UpdateSystemBars();
            if (_followsTheme) return;
            _followsTheme = true;
            FollowKeyboard();
            _preferences.PropertyChanged += (_, _) => MainThread.BeginInvokeOnMainThread(UpdateSystemBars);
#elif IOS
            if (_webView is not null) _recovery ??= PageRecovery.Install(_webView);
#endif
        });
    }

#if ANDROID
    private bool _followsTheme;
    private Android.Webkit.WebView? _webView;

    /// <summary>
    /// L'heure et la batterie s'affichent par-dessus l'app : foncées sur le thème clair, claires sinon. La barre de
    /// navigation est masquée, un balayage depuis le bord la rappelle.
    /// </summary>
    public void UpdateSystemBars()
    {
        if (Platform.CurrentActivity is not { Window: { } window } activity) return;
        var night = activity.Resources?.Configuration?.UiMode & Android.Content.Res.UiMode.NightMask;
        var isLight = _preferences.ThemeMode == AppThemeMode.Light
            || (_preferences.ThemeMode == AppThemeMode.System && night == Android.Content.Res.UiMode.NightNo);
        if (AndroidX.Core.View.WindowCompat.GetInsetsController(window, window.DecorView) is not { } bars) return;
        bars.AppearanceLightStatusBars = isLight;
        bars.AppearanceLightNavigationBars = isLight;
        bars.SystemBarsBehavior = AndroidX.Core.View.WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
        bars.Hide(AndroidX.Core.View.WindowInsetsCompat.Type.NavigationBars());
        UpdateInsets();
    }

    /// <summary>
    /// Donne à la page la place prise par les barres du système. Le <c>env(safe-area-inset-*)</c> du CSS ne compte,
    /// sur la plupart des Android, que l'encoche.
    /// </summary>
    private void UpdateInsets()
    {
        if (_webView is not { } view || AndroidX.Core.View.ViewCompat.GetRootWindowInsets(view) is not { } insets) return;
        if (insets.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.StatusBars()) is not { } bars) return;
        var density = view.Resources?.DisplayMetrics?.Density ?? 1;
        var script = string.Concat(new[] { ("top", bars.Top), ("right", bars.Right), ("bottom", bars.Bottom), ("left", bars.Left) }
            .Select(side => FormattableString.Invariant(
                $"document.documentElement.style.setProperty('--bar-{side.Item1}','{side.Item2 / density:0.##}px');")));
        view.EvaluateJavascript(
            "document.documentElement.setAttribute('data-bars','');" + script + KeyboardScript(KeyboardOverlap(view, insets) / density), null);
    }

    /// <summary>Ce que le clavier recouvre vraiment : rien si le système a déjà raccourci la page.</summary>
    private static int KeyboardOverlap(Android.Views.View view, AndroidX.Core.View.WindowInsetsCompat insets)
    {
        var keyboard = insets.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.Ime())?.Bottom ?? 0;
        if (keyboard == 0 || view.RootView is not { } root) return 0;
        var position = new int[2];
        view.GetLocationInWindow(position);
        return Math.Max(0, position[1] + view.Height - (root.Height - keyboard));
    }

    /// <summary>Le clavier s'ouvre sans changer la taille de la page : seule la fenêtre est prévenue.</summary>
    private void FollowKeyboard()
    {
        if (Platform.CurrentActivity?.Window?.DecorView is { } decor)
            AndroidX.Core.View.ViewCompat.SetOnApplyWindowInsetsListener(decor, new InsetsListener(view => view.Post(UpdateInsets)));
    }

    private sealed class InsetsListener(Action<Android.Views.View> onChanged)
        : Java.Lang.Object, AndroidX.Core.View.IOnApplyWindowInsetsListener
    {
        public AndroidX.Core.View.WindowInsetsCompat? OnApplyWindowInsets(
            Android.Views.View? view, AndroidX.Core.View.WindowInsetsCompat? insets)
        {
            if (view is null || insets is null) return insets;
            onChanged(view);
            return AndroidX.Core.View.ViewCompat.OnApplyWindowInsets(view, insets);
        }
    }
#elif IOS
    private WebKit.WKWebView? _webView;
    private PageRecovery? _recovery;
    private IDisposable? _keyboard;
    private IDisposable? _scroll;

    /// <summary>
    /// La page se raccourcit elle-même au-dessus du clavier. Safari, lui, ferait glisser toute la page, parfois sans
    /// la remettre en place : on la garde calée en haut.
    /// </summary>
    private void FollowKeyboard(WebKit.WKWebView view)
    {
        _keyboard = UIKit.UIKeyboard.Notifications.ObserveWillChangeFrame((_, e) =>
        {
            var keyboard = view.ConvertRectFromView(e.FrameEnd, null);
            // Clavier flottant ou coupé en deux : il ne touche pas le bas de l'écran, la page garde sa taille.
            var isDocked = keyboard.Bottom >= view.Bounds.Bottom - 1;
            var overlap = isDocked ? Math.Max(0, (double)(view.Bounds.Bottom - keyboard.Top)) : 0;
            view.EvaluateJavaScript(KeyboardScript(overlap), (_, _) => { });
        });
        _scroll = view.ScrollView.AddObserver("contentOffset", Foundation.NSKeyValueObservingOptions.New, _ =>
        {
            if (view.ScrollView.ContentOffset != CoreGraphics.CGPoint.Empty) view.ScrollView.ContentOffset = CoreGraphics.CGPoint.Empty;
        });
    }
#endif

    private static string KeyboardScript(double height) =>
        FormattableString.Invariant($"window.dartKeyboard&&dartKeyboard({height:0.##});");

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
        _webView = e.WebView;
        FollowKeyboard(e.WebView);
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
        _webView = view;
        // Rotation, écran partagé, barre rappelée : la place des barres change avec celle de la page.
        view.LayoutChange += (_, _) => UpdateInsets();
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
