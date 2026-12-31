using System.Runtime.InteropServices;
using Foundation;
using UIKit;
using WebKit;

namespace SambarreyDart.App.Services;

internal static partial class Diagnostics
{
    private const int MaxCaptures = 40;
    private static readonly TimeSpan CaptureInterval = TimeSpan.FromSeconds(5);

    private static WKWebView? _webView;

    /// <summary><c>Process.StartTime</c> n'existe pas sur iOS : on demande la date au noyau.</summary>
    private static TimeSpan TimeSinceProcessStart()
    {
        const int startTimeOffset = 80; // ri_proc_start_abstime dans rusage_info_v0
        var usage = new byte[1024];
        if (proc_pid_rusage(getpid(), 0, usage) != 0 || mach_timebase_info(out var timebase) != 0) return TimeSpan.Zero;
        var ticks = mach_absolute_time() - BitConverter.ToUInt64(usage, startTimeOffset);
        return TimeSpan.FromMilliseconds(ticks * (double)timebase.Numerator / timebase.Denominator / 1e6);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Timebase
    {
        public uint Numerator;
        public uint Denominator;
    }

    [DllImport("/usr/lib/libSystem.dylib")]
    private static extern int proc_pid_rusage(int pid, int flavor, byte[] buffer);

    [DllImport("/usr/lib/libSystem.dylib")]
    private static extern int getpid();

    [DllImport("/usr/lib/libSystem.dylib")]
    private static extern ulong mach_absolute_time();

    [DllImport("/usr/lib/libSystem.dylib")]
    private static extern int mach_timebase_info(out Timebase timebase);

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
