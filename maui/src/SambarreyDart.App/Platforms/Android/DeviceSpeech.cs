using System.Collections.Concurrent;
using Android.OS;
using Android.Speech.Tts;
using SambarreyDart.Presentation.Audio;
using Voice = Android.Speech.Tts.Voice;
using TextToSpeech = Android.Speech.Tts.TextToSpeech;

namespace SambarreyDart.App.Services;

/// <summary>Synthèse vocale d'Android, en français. Démarrée au premier usage.</summary>
internal sealed class DeviceSpeech : ISpeechSynthesizer
{
    private readonly Lazy<Task<TextToSpeech?>> _engine;
    private readonly ConcurrentDictionary<string, TaskCompletionSource> _speaking = new();
    private int _nextId;

    public DeviceSpeech() => _engine = new Lazy<Task<TextToSpeech?>>(StartAsync);

    public string VoiceStatus { get; private set; } = VoiceStatusMessages.Initializing;

    public event EventHandler? VoiceStatusChanged;

    public async Task SpeakAsync(string text, VoiceTone tone, CancellationToken cancellationToken = default)
    {
        var engine = await _engine.Value;
        if (engine is null || cancellationToken.IsCancellationRequested) return;

        var id = Interlocked.Increment(ref _nextId).ToString();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _speaking[id] = done;
        try
        {
            var profile = tone.Profile();
            engine.SetPitch((float)profile.Pitch);
            engine.SetSpeechRate((float)profile.SpeechRate);
            using var options = new Bundle();
            options.PutFloat(TextToSpeech.Engine.KeyParamVolume, (float)profile.Volume);
            if (engine.Speak(text, QueueMode.Flush, options, id) != OperationResult.Success) return;
            using (cancellationToken.Register(Stop)) await done.Task;
        }
        finally
        {
            _speaking.TryRemove(id, out _);
        }
    }

    public void Stop()
    {
        if (_engine.IsValueCreated && _engine.Value.IsCompletedSuccessfully) _engine.Value.Result?.Stop();
        foreach (var done in _speaking.Values) done.TrySetResult();
    }

    private async Task<TextToSpeech?> StartAsync()
    {
        var ready = new InitListener();
        var engine = new TextToSpeech(Android.App.Application.Context, ready);
        if (await ready.Result != OperationResult.Success)
        {
            SetStatus(VoiceStatusMessages.Unavailable);
            return null;
        }

        for (var attempt = 0; attempt < FrenchVoiceSelector.MaxSelectionAttempts; attempt++)
        {
            var voices = engine.Voices?.ToList() ?? [];
            var best = FrenchVoiceSelector.SelectBest(voices.Select(Describe));
            if (best is not null)
            {
                engine.SetVoice(voices.First(voice => voice.Name == best.Name));
                engine.SetOnUtteranceProgressListener(new Progress(_speaking));
                SetStatus(VoiceStatusMessages.Selected(best));
                return engine;
            }

            await Task.Delay(FrenchVoiceSelector.SelectionRetryDelayMs);
        }

        SetStatus(VoiceStatusMessages.NoFrenchVoiceInstalled);
        return null;
    }

    private static SpeechVoice Describe(Voice voice) => new(
        voice.Name ?? "",
        voice.Locale?.ToLanguageTag() ?? "",
        (int)voice.Quality,
        voice.IsNetworkConnectionRequired,
        voice.Features?.Contains(TextToSpeech.Engine.KeyFeatureNotInstalled) != true);

    private void SetStatus(string status)
    {
        VoiceStatus = status;
        VoiceStatusChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class InitListener : Java.Lang.Object, TextToSpeech.IOnInitListener
    {
        private readonly TaskCompletionSource<OperationResult> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<OperationResult> Result => _result.Task;

        public void OnInit(OperationResult status) => _result.TrySetResult(status);
    }

    private sealed class Progress(ConcurrentDictionary<string, TaskCompletionSource> speaking) : UtteranceProgressListener
    {
        public override void OnStart(string? utteranceId)
        {
        }

        public override void OnDone(string? utteranceId) => Finish(utteranceId);

        [Obsolete("Remplacée par OnError(string, TextToSpeechError), mais toujours abstraite.")]
        public override void OnError(string? utteranceId) => Finish(utteranceId);

        private void Finish(string? id)
        {
            if (id is not null && speaking.TryGetValue(id, out var done)) done.TrySetResult();
        }
    }
}
