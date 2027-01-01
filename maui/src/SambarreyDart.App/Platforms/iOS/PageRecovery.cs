using Foundation;
using SambarreyDart.App.Services;
using WebKit;

namespace SambarreyDart.App;

/// <summary>
/// Relance la page quand iOS l'arrête. La page vit dans son propre processus : sur un iPad qui manque de mémoire,
/// iOS peut le fermer seul, et MAUI n'en fait rien (l'écran reste vide). La partie, elle, est toujours dans la base.
///
/// MAUI pose son propre délégué de navigation : celui-ci lui transmet tout le reste.
/// </summary>
internal sealed class PageRecovery(WKNavigationDelegate inner) : WKNavigationDelegate
{
    /// <summary>Deux arrêts plus rapprochés que cela : l'écran ouvert est sans doute en cause, on revient à l'accueil.</summary>
    private static readonly TimeSpan TooSoon = TimeSpan.FromSeconds(30);

    private DateTime _lastStop = DateTime.MinValue;

    /// <summary>À appeler une fois la page affichée : MAUI a alors posé son délégué.</summary>
    public static PageRecovery? Install(WKWebView webView)
    {
        if (webView.NavigationDelegate is not WKNavigationDelegate inner || inner is PageRecovery) return null;
        var recovery = new PageRecovery(inner);
        webView.NavigationDelegate = recovery;
        return recovery;
    }

    public override void ContentProcessDidTerminate(WKWebView webView)
    {
        var now = DateTime.UtcNow;
        var goHome = now - _lastStop < TooSoon;
        _lastStop = now;
        Diagnostics.WriteMemory(goHome ? "PAGE ARRÊTÉE par iOS, de nouveau : retour à l'accueil" : "PAGE ARRÊTÉE par iOS : relancée");

        if (goHome && webView.Url is { } url && new NSUrl("/?accueil", url).AbsoluteUrl is { } home)
        {
            webView.LoadRequest(new NSUrlRequest(home));
        }
        else
        {
            webView.Reload();
        }
    }

    public override void DidStartProvisionalNavigation(WKWebView webView, WKNavigation navigation) =>
        inner.DidStartProvisionalNavigation(webView, navigation);

    public override void DecidePolicy(WKWebView webView, WKNavigationAction navigationAction, Action<WKNavigationActionPolicy> decisionHandler) =>
        inner.DecidePolicy(webView, navigationAction, decisionHandler);

    public override void DidReceiveServerRedirectForProvisionalNavigation(WKWebView webView, WKNavigation navigation) =>
        inner.DidReceiveServerRedirectForProvisionalNavigation(webView, navigation);

    public override void DidFailNavigation(WKWebView webView, WKNavigation navigation, NSError error) =>
        inner.DidFailNavigation(webView, navigation, error);

    public override void DidFailProvisionalNavigation(WKWebView webView, WKNavigation navigation, NSError error) =>
        inner.DidFailProvisionalNavigation(webView, navigation, error);

    public override void DidCommitNavigation(WKWebView webView, WKNavigation navigation) =>
        inner.DidCommitNavigation(webView, navigation);

    public override void DidFinishNavigation(WKWebView webView, WKNavigation navigation) =>
        inner.DidFinishNavigation(webView, navigation);
}
