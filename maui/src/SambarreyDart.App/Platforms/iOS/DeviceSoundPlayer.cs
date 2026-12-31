using System.Collections.Concurrent;
using AVFoundation;
using Foundation;
using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.App.Services;

/// <summary>
/// Clips MP3 embarqués, lus par AVAudioPlayer. Un clip absent ou illisible est ignoré.
/// Tout se passe sur un fil à part : ouvrir un fichier ne doit jamais retarder l'affichage d'un lancer.
/// </summary>
internal sealed class DeviceSoundPlayer : ISoundPlayer
{
    private readonly Lazy<Dictionary<string, string>> _clips = new(FindClips);
    private readonly ConcurrentDictionary<AVAudioPlayer, TaskCompletionSource> _playing = new();
    private int _sessionReady;

    public bool HasClip(string name) => _clips.Value.ContainsKey(name);

    public Task PlayAsync(string name, double volume, CancellationToken cancellationToken = default) =>
        _clips.Value.TryGetValue(name, out var path)
            ? Task.Run(() => PlayFileAsync(path, volume, cancellationToken), CancellationToken.None)
            : Task.CompletedTask;

    public void StopAll()
    {
        foreach (var done in _playing.Values) done.TrySetResult();
    }

    private async Task PlayFileAsync(string path, double volume, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return;
        PrepareSession();

        using var url = NSUrl.FromFilename(path);
        using var player = AVAudioPlayer.FromUrl(url, out var error);
        if (player is null || error is not null) return;

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        player.Volume = (float)Math.Clamp(volume, 0, 1);
        if (!player.Play()) return;

        _playing[player] = done;
        try
        {
            using (cancellationToken.Register(() => done.TrySetResult()))
            {
                // La durée du clip suffit : l'évènement de fin d'AVAudioPlayer se perd hors du fil principal.
                await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(player.Duration + 0.05), CancellationToken.None));
            }
        }
        finally
        {
            _playing.TryRemove(player, out _);
            player.Stop();
        }
    }

    /// <summary>Se mêle à la musique d'une autre app, et sort même avec le bouton silence de l'iPad.</summary>
    private void PrepareSession()
    {
        if (Interlocked.Exchange(ref _sessionReady, 1) == 1) return;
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
