using System.Collections.Concurrent;
using Android.Media;
using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.App.Services;

/// <summary>Clips MP3 embarqués, lus par MediaPlayer. Un clip absent ou illisible est ignoré.</summary>
internal sealed class DeviceSoundPlayer : ISoundPlayer
{
    private readonly Lazy<Dictionary<string, string>> _clips = new(FindClips);
    private readonly ConcurrentDictionary<MediaPlayer, TaskCompletionSource> _playing = new();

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
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var player = new MediaPlayer();
        try
        {
            using (var file = Android.App.Application.Context.Assets!.OpenFd(path))
            {
                player.SetDataSource(file.FileDescriptor, file.StartOffset, file.Length);
            }

            player.Completion += (_, _) => done.TrySetResult();
            player.Error += (_, _) => done.TrySetResult();
            var level = (float)Math.Clamp(volume, 0, 1);
            player.SetVolume(level, level);
            player.Prepare();
            if (cancellationToken.IsCancellationRequested) return;

            _playing[player] = done;
            player.Start();
            using (cancellationToken.Register(() => done.TrySetResult())) await done.Task;
        }
        catch (Exception e) when (e is Java.Lang.Exception or IOException)
        {
            // Un son qui ne sort pas ne doit jamais gêner la partie.
        }
        finally
        {
            _playing.TryRemove(player, out _);
            player.Release();
            player.Dispose();
        }
    }

    private static Dictionary<string, string> FindClips()
    {
        var clips = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var folder in new[] { "sons", "sons-prives" })
        {
            foreach (var file in Android.App.Application.Context.Assets?.List(folder) ?? [])
            {
                if (file.EndsWith(".mp3", StringComparison.Ordinal)) clips[Path.GetFileNameWithoutExtension(file)] = $"{folder}/{file}";
            }
        }

        return clips;
    }
}
