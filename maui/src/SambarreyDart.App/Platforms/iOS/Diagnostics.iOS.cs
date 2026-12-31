using Foundation;
using UIKit;
using WebKit;

namespace SambarreyDart.App.Services;

internal static partial class Diagnostics
{
    private const int MaxCaptures = 40;
    private static readonly TimeSpan CaptureInterval = TimeSpan.FromSeconds(5);

    private static WKWebView? _webView;

    public static void Attach(WKWebView webView) => _webView = webView;

    static partial void StartTrial() => _ = RunTrialAsync();

    private static async Task RunTrialAsync()
    {
        var folder = Path.Combine(Folder, "captures");
        Directory.CreateDirectory(folder);
        Write("MODE ESSAI, iOS " + UIDevice.CurrentDevice.SystemVersion);

        for (var i = 0; ; i = (i + 1) % MaxCaptures)
        {
            try
            {
                Capture(Path.Combine(folder, $"{i:00}.png"));
                if (_webView is not null)
                {
                    var errors = await _webView.EvaluateJavaScriptAsync(
                        "(function () { var e = window.dartErrors.join('\\n'); window.dartErrors = []; return e; })()");
                    if (errors?.ToString() is { Length: > 0 } text) Write("PAGE : " + text);
                }
            }
            catch (Exception e)
            {
                Write("Capture impossible : " + e.Message);
            }

            await Task.Delay(CaptureInterval);
        }
    }

    private static void Capture(string path)
    {
        if (UIApplication.SharedApplication.KeyWindow is not { } window) return;
        using var renderer = new UIGraphicsImageRenderer(window.Bounds.Size);
        using var image = renderer.CreateImage(_ => window.DrawViewHierarchy(window.Bounds, false));
        using var png = image.AsPNG();
        png?.Save(path, true);
    }
}
