namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Personnalité vocale d'un joueur : comment on l'appelle et ce qu'on lui balance
/// selon ce qu'il vient de faire.
///
/// Les phrases contiennent <c>{nom}</c>, remplacé par <see cref="SpokenName"/> au moment de parler.
/// </summary>
public sealed record PlayerPersona
{
    private static readonly IReadOnlyList<Announcement> NoPhrase = [];

    private readonly IReadOnlyDictionary<AnnounceMoment, IReadOnlyList<Announcement>> _phrases;

    public PlayerPersona(
        string key,
        IEnumerable<string> aliases,
        string? spokenNameOverride,
        IReadOnlyDictionary<AnnounceMoment, IReadOnlyList<Announcement>> phrases)
    {
        Key = key;
        Aliases = new HashSet<string>(aliases, StringComparer.Ordinal);
        SpokenNameOverride = spokenNameOverride;
        _phrases = phrases;
    }

    /// <summary>
    /// Identifiant stable (ex. « laura ») utilisé pour nommer les clips attendus si cette
    /// personnalité a été enregistrée avec une vraie voix.
    /// </summary>
    public string Key { get; }

    /// <summary>Prénoms (normalisés, sans accent) qui activent cette personnalité.</summary>
    public IReadOnlySet<string> Aliases { get; }

    /// <summary>Nom prononcé : permet d'inverser les prénoms des jumeaux.</summary>
    public string? SpokenNameOverride { get; }

    public string SpokenName(string realName) => SpokenNameOverride ?? realName;

    /// <summary>
    /// Les phrases prévues pour ce moment, texte brut (<c>{nom}</c> non remplacé), dans l'ordre
    /// qui numérote les clips. Vide si la personnalité n'a rien à dire.
    /// </summary>
    public IReadOnlyList<Announcement> PhrasesFor(AnnounceMoment moment) =>
        _phrases.TryGetValue(moment, out var options) ? options : NoPhrase;

    /// <summary>
    /// Nom du clip d'une phrase : <c>voice_{personnalité}_{moment}_{numéro}</c>, numéro à partir de 1.
    /// Doit correspondre exactement au nom de fichier documenté dans le script d'enregistrement
    /// (voir docs/enregistrement-voix.md).
    /// </summary>
    public static string ClipName(string clipKey, AnnounceMoment moment, int number) =>
        $"voice_{clipKey}_{moment.ClipSegment()}_{number}";

    /// <summary>
    /// Phrase au hasard pour ce moment, ou null si la personnalité n'a rien à dire.
    ///
    /// <paramref name="clipKey"/> permet de nommer le clip d'après une autre personnalité : le repli
    /// générique s'en sert pour rester dans la voix du joueur concerné plutôt que de
    /// basculer sur celle du commentateur par défaut.
    /// </summary>
    public Announcement? Pick(
        AnnounceMoment moment,
        string realName,
        string? clipKey = null,
        Random? random = null)
    {
        var options = PhrasesFor(moment);
        if (options.Count == 0)
        {
            return null;
        }

        var index = (random ?? Random.Shared).Next(options.Count);
        var chosen = options[index];
        return chosen with
        {
            Text = chosen.Text.Replace("{nom}", SpokenName(realName), StringComparison.Ordinal),
            VoiceClipName = ClipName(clipKey ?? Key, moment, index + 1),
        };
    }
}
