using SambarreyDart.Presentation.Audio;
using SambarreyDart.Presentation.Common;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Presentation.DevLab;

/// <summary>Une phrase d'essai de la synthèse, dite avec une intonation donnée.</summary>
public sealed record SpeechSample(VoiceTone Tone, string Label, string Text);

/// <summary>Les essais de son : écouter chaque clip embarqué et chaque intonation, sans effet sur la partie.</summary>
public sealed class DevLabViewModel(
    ISoundPlayer soundPlayer, ISpeechSynthesizer synthesizer, IAppPreferences preferences) : ViewModelBase
{
    private CancellationTokenSource? _playback;

    /// <summary>Les familles de clips ; null tant que l'inventaire n'est pas fait.</summary>
    public IReadOnlyList<ClipCategory>? Categories { get; private set; }

    public string? Error { get; private set; }

    public static IReadOnlyList<SpeechSample> SpeechSamples { get; } =
    [
        new(VoiceTone.Normal, "Normal", "Au tour de Camille, soixante points à faire."),
        new(VoiceTone.Shout, "Cri", "Triple vingt ! Quelle fléchette !"),
        new(VoiceTone.Whisper, "Chuchotement", "Silence, il ne reste qu'un double."),
        new(VoiceTone.Cry, "Pleurs", "Encore raté, ce n'est pas juste."),
        new(VoiceTone.Laugh, "Rire", "Le mur n'avait rien demandé."),
        new(VoiceTone.Excited, "Enthousiasme", "Superbe volée, continue comme ça !"),
        new(VoiceTone.Solemn, "Solennel", "Mesdames et messieurs, la finale."),
        new(VoiceTone.Disappointed, "Déception", "Bust. On efface tout."),
        new(VoiceTone.Surprised, "Surprise", "Non ! En plein dans le bull ?"),
    ];

    public override async Task OnAppearingAsync()
    {
        // Près de trois cents noms à vérifier : hors du thread de l'écran, et une seule fois.
        Categories ??= await Task.Run(() => ClipCatalog.Existing(soundPlayer.HasClip));
        OnPropertyChanged(nameof(Categories));
    }

    public override Task OnDisappearingAsync()
    {
        Stop();
        return Task.CompletedTask;
    }

    public Task PlayAsync(ClipEntry clip) =>
        RunAsync(token => soundPlayer.PlayAsync(clip.ClipName, preferences.EffectsVolume, token));

    public Task SpeakAsync(SpeechSample sample) =>
        RunAsync(token => synthesizer.SpeakAsync(sample.Text, sample.Tone, token));

    /// <summary>Coupe ce qui sort. Un essai à la fois : deux clips superposés ne se comparent pas.</summary>
    public void Stop()
    {
        _playback?.Cancel();
        _playback = null;
        try
        {
            soundPlayer.StopAll();
            synthesizer.Stop();
        }
        catch (Exception)
        {
            // Rien ne sortait, ou le moteur est en panne : dans les deux cas il n'y a rien à couper.
        }
    }

    private async Task RunAsync(Func<CancellationToken, Task> play)
    {
        Stop();
        var playback = new CancellationTokenSource();
        _playback = playback;
        SetError(null);
        try
        {
            await play(playback.Token);
        }
        catch (OperationCanceledException)
        {
            // Coupé par l'essai suivant.
        }
        catch (Exception error)
        {
            SetError($"Lecture impossible : {error.Message}");
        }
    }

    private void SetError(string? error)
    {
        if (Error == error) return;
        Error = error;
        OnPropertyChanged(nameof(Error));
    }
}
