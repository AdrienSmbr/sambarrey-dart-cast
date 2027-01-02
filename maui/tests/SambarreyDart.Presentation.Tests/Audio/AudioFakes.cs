using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.Presentation.Tests.Audio;

/// <summary>Journal commun aux deux faux : c'est l'ordre global de ce qui sort qui compte.</summary>
internal sealed class AudioJournal
{
    private readonly List<string> _entries = [];

    public IReadOnlyList<string> Entries
    {
        get
        {
            lock (_entries)
            {
                return _entries.ToList();
            }
        }
    }

    public void Add(string entry)
    {
        lock (_entries)
        {
            _entries.Add(entry);
        }
    }

    /// <summary>Attend qu'une condition devienne vraie : la file avance sur un autre fil.</summary>
    public static async Task Eventually(Func<bool> condition, string because)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail($"Jamais arrivé : {because}");
            }

            await Task.Delay(2);
        }
    }
}

/// <summary>
/// Faux lecteur de clips. Par défaut une lecture se termine tout de suite ; avec
/// <see cref="HoldPlayback"/> elle dure jusqu'à <see cref="Finish"/>.
/// </summary>
internal sealed class FakeSoundPlayer(AudioJournal journal) : ISoundPlayer
{
    private readonly object _gate = new();
    private readonly Dictionary<string, TaskCompletionSource> _playing = [];
    private readonly List<(string Name, double Volume)> _played = [];
    private readonly List<string> _cut = [];

    /// <summary>Les clips embarqués. Vide : la situation des premières semaines, sans aucun clip.</summary>
    public HashSet<string> Clips { get; } = [];

    /// <summary>Quand vrai, tous les noms existent.</summary>
    public bool HasEveryClip { get; set; }

    public bool HoldPlayback { get; set; }

    public Exception? HasClipFailure { get; set; }

    public Exception? PlayFailure { get; set; }

    /// <summary>Quand vrai, la lecture échoue après coup plutôt qu'à l'appel.</summary>
    public bool FailAsynchronously { get; set; }

    public int StopAllCount { get; private set; }

    public IReadOnlyList<(string Name, double Volume)> Played
    {
        get
        {
            lock (_gate)
            {
                return _played.ToList();
            }
        }
    }

    public IReadOnlyList<string> PlayedNames => Played.Select(played => played.Name).ToList();

    /// <summary>Clips coupés par l'annulation de leur jeton.</summary>
    public IReadOnlyList<string> Cut
    {
        get
        {
            lock (_gate)
            {
                return _cut.ToList();
            }
        }
    }

    public bool HasClip(string name)
    {
        if (HasClipFailure is not null)
        {
            throw HasClipFailure;
        }

        return HasEveryClip || Clips.Contains(name);
    }

    public Task PlayAsync(string name, double volume, CancellationToken cancellationToken = default)
    {
        // Avant d'être visible dans le journal : un test appelle Finish dès qu'il y voit le clip.
        var completion = new TaskCompletionSource();
        lock (_gate)
        {
            if (HoldPlayback && PlayFailure is null) _playing[name] = completion;
            _played.Add((name, volume));
        }

        journal.Add($"clip:{name}");

        if (PlayFailure is not null)
        {
            return FailAsynchronously ? Task.FromException(PlayFailure) : throw PlayFailure;
        }

        if (!HoldPlayback)
        {
            return Task.CompletedTask;
        }

        cancellationToken.Register(() =>
        {
            lock (_gate)
            {
                _cut.Add(name);
            }

            completion.TrySetCanceled(cancellationToken);
        });
        return completion.Task;
    }

    public void StopAll() => StopAllCount++;

    /// <summary>Le clip arrive au bout de sa lecture.</summary>
    public void Finish(string name)
    {
        TaskCompletionSource completion;
        lock (_gate)
        {
            completion = _playing[name];
            _playing.Remove(name);
        }

        completion.TrySetResult();
    }
}

/// <summary>
/// Fausse synthèse vocale. Par défaut une phrase se termine tout de suite ; avec
/// <see cref="HoldSpeech"/> elle dure jusqu'à <see cref="Finish"/>.
/// </summary>
internal sealed class FakeSpeechSynthesizer(AudioJournal journal) : ISpeechSynthesizer
{
    private readonly object _gate = new();
    private readonly List<(string Text, VoiceTone Tone)> _spoken = [];
    private readonly List<CancellationToken> _tokens = [];
    private TaskCompletionSource? _current;
    private string _voiceStatus = VoiceStatusMessages.Initializing;

    public bool HoldSpeech { get; set; }

    /// <summary>Un moteur qui ne rappelle jamais : ni fin de phrase, ni réaction à l'annulation.</summary>
    public bool NeverCallsBack { get; set; }

    public Exception? SpeakFailure { get; set; }

    public int StopCount { get; private set; }

    public IReadOnlyList<(string Text, VoiceTone Tone)> Spoken
    {
        get
        {
            lock (_gate)
            {
                return _spoken.ToList();
            }
        }
    }

    public IReadOnlyList<string> SpokenTexts => Spoken.Select(spoken => spoken.Text).ToList();

    /// <summary>Les jetons reçus, dans l'ordre des phrases.</summary>
    public IReadOnlyList<CancellationToken> Tokens
    {
        get
        {
            lock (_gate)
            {
                return _tokens.ToList();
            }
        }
    }

    public string VoiceStatus
    {
        get => _voiceStatus;
        set
        {
            _voiceStatus = value;
            VoiceStatusChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? VoiceStatusChanged;

    public bool HasStatusListeners => VoiceStatusChanged is not null;

    public Task SpeakAsync(string text, VoiceTone tone, CancellationToken cancellationToken = default)
    {
        // Avant d'être visible dans le journal : un test appelle Finish dès qu'il y voit la phrase.
        var completion = new TaskCompletionSource();
        lock (_gate)
        {
            if (HoldSpeech) _current = completion;
            _spoken.Add((text, tone));
            _tokens.Add(cancellationToken);
        }

        journal.Add($"tts:{text}");

        if (SpeakFailure is not null)
        {
            throw SpeakFailure;
        }

        if (NeverCallsBack)
        {
            return new TaskCompletionSource().Task;
        }

        if (!HoldSpeech)
        {
            return Task.CompletedTask;
        }

        cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));
        return completion.Task;
    }

    public void Stop() => StopCount++;

    /// <summary>La phrase en cours arrive à sa fin.</summary>
    public void Finish()
    {
        TaskCompletionSource? completion;
        lock (_gate)
        {
            completion = _current;
            _current = null;
        }

        Assert.NotNull(completion);
        completion.TrySetResult();
    }
}

/// <summary>Hasard dirigé : rend toujours l'index demandé (ramené dans les bornes).</summary>
internal sealed class FixedRandom(int index) : Random
{
    public override int Next(int maxValue) => Math.Min(index, maxValue - 1);
}
