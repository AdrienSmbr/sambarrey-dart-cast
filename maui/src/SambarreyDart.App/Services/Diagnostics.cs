using System.Diagnostics;

namespace SambarreyDart.App.Services;

/// <summary>
/// Journal de mise au point, dans le dossier Documents de l'app.
///
/// À chaque lancement : les étapes du démarrage, les écrans ouverts, les erreurs et les blocages. Si le fichier
/// <c>essai.flag</c> est présent : une capture de l'écran toutes les cinq secondes dans <c>captures/</c>. Le fichier
/// ne vaut que pour un lancement : ces captures pèsent trop lourd pour un iPad de 1 Go si on les oublie.
/// </summary>
internal static partial class Diagnostics
{
    private const int MaxJournalBytes = 200_000;

    private static readonly string Folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    private static readonly string JournalPath = Path.Combine(Folder, "journal.txt");
    private static readonly object Gate = new();
    private static readonly List<string> Marks = [];
    private static DateTime _processStart;
    private static bool _started;
    private static bool _launched;

    public static bool IsTrial { get; private set; }

    public static void Start()
    {
        if (_started) return;
        _started = true;
        _processStart = ReadProcessStart();
        IsTrial = ConsumeTrialFlag();

        Mark("code de l'app");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Write("EXCEPTION : " + e.ExceptionObject);
        FollowSystem();
        TaskScheduler.UnobservedTaskException += (_, e) => Write("TÂCHE EN ÉCHEC : " + e.Exception);
    }

    /// <summary>Note une étape du démarrage, en millisecondes depuis la création du processus.</summary>
    public static void Mark(string step)
    {
        lock (Gate) Marks.Add($"{step} {(DateTime.UtcNow - _processStart).TotalMilliseconds:F0} ms");
    }

    /// <summary>Premier rendu de Blazor : clôt et enregistre le relevé, hors du fil d'affichage.</summary>
    public static void FirstRender()
    {
        if (_launched)
        {
            // Page relancée en cours de route : ce n'est pas un démarrage, ses temps n'auraient pas de sens.
            _ = Task.Run(() => Write("PAGE RELANCÉE : affichée"));
            return;
        }

        _launched = true;
        Mark("premier rendu");
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            // Le rendu part vers la page puis s'affiche : l'image suivante est la première visible.
            await Task.Delay(1);
            Mark("première image");
            string line;
            lock (Gate) line = "DÉMARRAGE : " + string.Join(" ; ", Marks);
            _ = Task.Run(() => Write(line));
            StartWatch();
            if (IsTrial) StartTrial();
        });
    }

    public static void Write(string message)
    {
        lock (Gate)
        {
            try
            {
                // Seuls les derniers lancements intéressent : le journal repart de zéro quand il grossit.
                if (File.Exists(JournalPath) && new FileInfo(JournalPath).Length > MaxJournalBytes) File.Delete(JournalPath);
                File.AppendAllText(JournalPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}\n");
            }
            catch (Exception)
            {
                // Un journal impossible à écrire ne doit gêner personne.
            }
        }
    }

    private static bool ConsumeTrialFlag()
    {
        var flag = Path.Combine(Folder, "essai.flag");
        if (!File.Exists(flag)) return false;
        try
        {
            File.Delete(flag);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static DateTime ReadProcessStart()
    {
        try
        {
#if IOS
            return DateTime.UtcNow - TimeSinceProcessStart();
#else
            return Process.GetCurrentProcess().StartTime.ToUniversalTime();
#endif
        }
        catch (Exception)
        {
            return DateTime.UtcNow;
        }
    }

    static partial void StartTrial();

    static partial void StartWatch();

    static partial void FollowSystem();
}
