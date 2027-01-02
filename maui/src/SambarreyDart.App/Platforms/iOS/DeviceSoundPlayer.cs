using AVFoundation;
using CoreFoundation;
using Foundation;
using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.App.Services;

/// <summary>
/// Clips MP3 embarqués, lus par AVAudioPlayer. Un clip absent ou illisible est ignoré.
/// Tout se passe sur une file à part : ouvrir un fichier ne doit jamais retarder l'affichage d'un lancer. Et sur cette
/// file seulement : un AVAudioPlayer ne supporte pas d'être manipulé par plusieurs fils.
/// </summary>
internal sealed class DeviceSoundPlayer : ISoundPlayer
{
    /// <summary>
    /// iOS signale la fin d'un clip de son côté, un peu après la dernière note. Un lecteur libéré à ce moment-là peut
    /// faire tomber l'app : on le garde le temps que tout soit retombé.
    /// </summary>
    private static readonly TimeSpan ReleaseDelay = TimeSpan.FromSeconds(3);

    private readonly Lazy<Dictionary<string, string>> _clips = new(FindClips);
    private readonly DispatchQueue _queue = new("com.sambarrey.dart.sons");
    private readonly Dictionary<AVAudioPlayer, TaskCompletionSource> _playing = new(ReferenceEqualityComparer.Instance);
    private bool _sessionReady;

    public bool HasClip(string name) => _clips.Value.ContainsKey(name);

    public async Task PlayAsync(string name, double volume, CancellationToken cancellationToken = default)
    {
        if (!_clips.Value.TryGetValue(name, out var path)) return;

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        AVAudioPlayer? player = null;
        Run(() => player = Start(path, volume, done, cancellationToken), onError: () => done.TrySetResult());
        // Une file en série : au moment de couper, le départ du clip est forcément déjà passé.
        using var registration = cancellationToken.Register(() => Run(() => Finish(player)));
        await done.Task.ConfigureAwait(false);
    }

    public void StopAll() => Run(() =>
    {
        foreach (var player in _playing.Keys.ToList()) Finish(player);
    });

    private AVAudioPlayer? Start(string path, double volume, TaskCompletionSource done, CancellationToken cancellationToken)
    {
        AVAudioPlayer? player = null;
        if (!cancellationToken.IsCancellationRequested)
        {
            PrepareSession();
            using var url = NSUrl.FromFilename(path);
            player = AVAudioPlayer.FromUrl(url, out _);
        }

        if (player is null)
        {
            done.TrySetResult();
            return null;
        }

        _playing[player] = done;
        player.Volume = (float)Math.Clamp(volume, 0, 1);
        // La durée du clip suffit : l'évènement de fin d'AVAudioPlayer se perd hors du fil principal.
        if (player.Play()) RunAfter(TimeSpan.FromSeconds(player.Duration + 0.05), () => Finish(player));
        else Finish(player);
        return player;
    }

    private void Finish(AVAudioPlayer? player)
    {
        if (player is null || !_playing.Remove(player, out var done)) return;
        done.TrySetResult();
        RunAfter(ReleaseDelay, player.Dispose);
        player.Stop();
    }

    /// <summary>Sur la file des sons. Une exception qui en sortirait arrêterait l'app : un son raté reste un silence.</summary>
    private void Run(Action action, Action? onError = null) => _queue.DispatchAsync(() => Guard(action, onError));

    private void RunAfter(TimeSpan delay, Action action) =>
        _queue.DispatchAfter(new DispatchTime(DispatchTime.Now, delay), () => Guard(action));

    private static void Guard(Action action, Action? onError = null)
    {
        try
        {
            action();
        }
        catch (Exception error)
        {
            Diagnostics.Write("SON : " + error.Message);
            onError?.Invoke();
        }
    }

    /// <summary>Se mêle à la musique d'une autre app, et sort même avec le bouton silence de l'iPad.</summary>
    private void PrepareSession()
    {
        if (_sessionReady) return;
        _sessionReady = true;
        var session = AVAudioSession.SharedInstance();
        session.SetCategory(AVAudioSessionCategory.Playback, AVAudioSessionCategoryOptions.MixWithOthers);
        session.SetActive(true);
    }

    private static Dictionary<string, string> FindClips()
    {
        var clips = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var folder in new[] { "sons", "sons-prives" })
        {
            var path = Path.Combine(NSBundle.MainBundle.ResourcePath ?? "", folder);
            if (!Directory.Exists(path)) continue;
            foreach (var file in Directory.EnumerateFiles(path, "*.mp3")) clips[Path.GetFileNameWithoutExtension(file)] = file;
        }

        return clips;
    }
}
