using System.Runtime.InteropServices;
using Foundation;
using UIKit;
using WebKit;

namespace SambarreyDart.App.Services;

internal static partial class Diagnostics
{
    private const int MaxCaptures = 40;
    private static readonly TimeSpan CaptureInterval = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan WatchInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

    private static WKWebView? _webView;
    private static volatile bool _isVisible = true;
    private static int _pauses;

    /// <summary><c>Process.StartTime</c> n'existe pas sur iOS : on demande la date au noyau.</summary>
    private static TimeSpan TimeSinceProcessStart()
    {
        const int startTimeOffset = 80; // ri_proc_start_abstime
        if (ReadUsage() is not { } usage || mach_timebase_info(out var timebase) != 0) return TimeSpan.Zero;
        var ticks = mach_absolute_time() - BitConverter.ToUInt64(usage, startTimeOffset);
        return TimeSpan.FromMilliseconds(ticks * (double)timebase.Numerator / timebase.Denominator / 1e6);
    }

    /// <summary>La structure rusage_info_v0 du processus.</summary>
    private static byte[]? ReadUsage()
    {
        var usage = new byte[1024];
        return proc_pid_rusage(getpid(), 0, usage) == 0 ? usage : null;
    }

    /// <summary>Note un évènement avec la mémoire prise par l'app, sans celle de la page, qui a son propre processus.</summary>
    public static void WriteMemory(string message)
    {
        const int footprintOffset = 72; // ri_phys_footprint
        var megabytes = ReadUsage() is { } usage ? BitConverter.ToUInt64(usage, footprintOffset) / 1_048_576 : 0;
        Write($"{message} ({megabytes} Mo)");
    }

    /// <summary>
    /// Ce qu'il faut pour comprendre après coup une app qui se ferme seule : un DÉMARRAGE sans ARRIÈRE-PLAN juste
    /// avant veut dire que l'app est tombée à l'écran.
    /// </summary>
    static partial void FollowSystem()
    {
        ObjCRuntime.Runtime.MarshalObjectiveCException += (_, e) => Write($"EXCEPTION iOS : {e.Exception?.Name} {e.Exception?.Reason}");
        ObjCRuntime.Runtime.MarshalManagedException += (_, e) => Write("EXCEPTION dans un appel d'iOS : " + e.Exception);

        var center = NSNotificationCenter.DefaultCenter;
        center.AddObserver(UIApplication.DidEnterBackgroundNotification, _ =>
        {
            Interlocked.Increment(ref _pauses);
            _isVisible = false;
            WriteMemory("ARRIÈRE-PLAN");
        });
        center.AddObserver(UIApplication.WillEnterForegroundNotification, _ =>
        {
            _isVisible = true;
            WriteMemory("PREMIER PLAN");
        });
        center.AddObserver(UIApplication.WillTerminateNotification, _ => WriteMemory("FERMETURE"));
        center.AddObserver(UIApplication.DidReceiveMemoryWarningNotification, _ =>
        {
            WriteMemory("MÉMOIRE BASSE");
            // Rendre tout de suite ce qui ne sert plus, avant qu'iOS ne ferme l'app.
            Task.Run(GC.Collect);
        });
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

    static partial void StartWatch() => _ = Task.Run(WatchAsync);

    /// <summary>
    /// Un écran figé ne laisse aucun rapport dans iOS. Toutes les quelques secondes, on demande donc un signe de vie à
    /// l'app puis à la page, et on note celle qui ne répond pas. Les erreurs de la page sont relevées au passage.
    /// </summary>
    private static async Task WatchAsync()
    {
        while (true)
        {
            await Task.Delay(WatchInterval).ConfigureAwait(false);
            if (!_isVisible) continue;
            try
            {
                await ExpectAsync(MainThread.InvokeOnMainThreadAsync(() => { }), "l'app").ConfigureAwait(false);
                if (_webView is not { } view) continue;
                var reply = MainThread.InvokeOnMainThreadAsync(() => view.EvaluateJavaScriptAsync(
                    "(function () { var e = (window.dartErrors || []).join('\\n'); window.dartErrors = []; return e; })()"));
                await ExpectAsync(reply, "la page").ConfigureAwait(false);
                if ((await reply.ConfigureAwait(false))?.ToString() is { Length: > 0 } errors) Write("ERREUR DE LA PAGE : " + errors);
            }
            catch (Exception)
            {
                // La page a été arrêtée pendant la question : PageRecovery le note.
            }
        }
    }

    private static async Task ExpectAsync(Task reply, string who)
    {
        var pauses = Volatile.Read(ref _pauses);
        var asked = Environment.TickCount64;
        await Task.WhenAny(reply, Task.Delay(Patience)).ConfigureAwait(false);
        // Une app mise en pause entre-temps ne pouvait pas répondre.
        if (reply.IsCompleted || pauses != Volatile.Read(ref _pauses)) return;
        WriteMemory($"FIGÉ : {who} ne répond plus");
        await reply.ConfigureAwait(false);
        Write($"{who} répond de nouveau, après {(Environment.TickCount64 - asked) / 1000} s");
    }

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
