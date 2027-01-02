using AVFoundation;
using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.App.Services;

/// <summary>Synthèse vocale d'iOS, en français. Créée au premier usage, toujours sur le fil principal.</summary>
internal sealed class DeviceSpeech : ISpeechSynthesizer
{
    private AVSpeechSynthesizer? _synthesizer;
    private AVSpeechSynthesisVoice? _voice;
    private TaskCompletionSource? _speaking;
    private bool _ready;

    public string VoiceStatus { get; private set; } = VoiceStatusMessages.Initializing;

    public event EventHandler? VoiceStatusChanged;

    public async Task SpeakAsync(string text, VoiceTone tone, CancellationToken cancellationToken = default)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = cancellationToken.Register(Stop);
        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                Prepare();
                if (_voice is null || cancellationToken.IsCancellationRequested)
                {
                    done.TrySetResult();
                    return;
                }

                _speaking = done;
                var profile = tone.Profile();
                _synthesizer!.SpeakUtterance(new AVSpeechUtterance(text)
                {
                    Voice = _voice,
                    Rate = Math.Clamp(
                        AVSpeechUtterance.DefaultSpeechRate * (float)profile.SpeechRate,
                        AVSpeechUtterance.MinimumSpeechRate,
                        AVSpeechUtterance.MaximumSpeechRate),
                    PitchMultiplier = (float)Math.Clamp(profile.Pitch, 0.5, 2),
                    Volume = (float)Math.Clamp(profile.Volume, 0, 1),
                });
            }
            catch (Exception)
            {
                done.TrySetResult();
            }
        });
        await done.Task;
    }

    public void Stop() => MainThread.BeginInvokeOnMainThread(() =>
    {
        _synthesizer?.StopSpeaking(AVSpeechBoundary.Immediate);
        _speaking?.TrySetResult();
    });

    private void Prepare()
    {
        if (_ready) return;
        _ready = true;
        _synthesizer = new AVSpeechSynthesizer();
        _synthesizer.DidFinishSpeechUtterance += (_, _) => _speaking?.TrySetResult();
        _synthesizer.DidCancelSpeechUtterance += (_, _) => _speaking?.TrySetResult();

        var voices = AVSpeechSynthesisVoice.GetSpeechVoices();
        var best = FrenchVoiceSelector.SelectBest(
            voices.Select(voice => new SpeechVoice(voice.Name, voice.Language, (int)voice.Quality)));
        _voice = best is null ? null : voices.FirstOrDefault(voice => voice.Name == best.Name && voice.Language == best.Language);
        VoiceStatus = best is null ? VoiceStatusMessages.NoFrenchVoiceInstalled : VoiceStatusMessages.Selected(best);
        VoiceStatusChanged?.Invoke(this, EventArgs.Empty);
    }
}
