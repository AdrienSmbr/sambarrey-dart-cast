using SambarreyDart.Presentation.Audio;

namespace SambarreyDart.Presentation.DevLab;

/// <summary>Un clip attendu par l'app et ce qu'on y entend.</summary>
public sealed record ClipEntry(string ClipName, string Label);

/// <summary>Une famille de clips : ceux qui existent, sur tous ceux que l'app sait jouer.</summary>
public sealed record ClipCategory(string Title, IReadOnlyList<ClipEntry> Clips, int ExpectedCount);

/// <summary>Tous les clips que l'app peut demander, rangés par famille, et ceux qui sont réellement embarqués.</summary>
public static class ClipCatalog
{
    /// <summary>Les familles, chacune réduite aux clips que <paramref name="hasClip"/> connaît.</summary>
    public static IReadOnlyList<ClipCategory> Existing(Func<string, bool> hasClip)
    {
        var categories = new List<ClipCategory>
        {
            Filter("Bruitages", GameSoundExtensions.All.Select(sound => new ClipEntry(sound.ResourceName(), LabelOf(sound))), hasClip),
            Filter("Chiffres en français", Numbers(SpokenNumberLanguage.French), hasClip),
            Filter("Chiffres en anglais", Numbers(SpokenNumberLanguage.English), hasClip),
        };
        foreach (var persona in PlayerPersonas.Named()) categories.Add(Filter($"Voix : {DisplayName(persona)}", Phrases(persona), hasClip));
        categories.Add(Filter("Voix : joueurs de passage", Phrases(PlayerPersonas.DefaultPersona()), hasClip));
        return categories;
    }

    private static ClipCategory Filter(string title, IEnumerable<ClipEntry> expected, Func<string, bool> hasClip)
    {
        var all = expected.ToList();
        return new ClipCategory(title, all.Where(clip => hasClip(clip.ClipName)).ToList(), all.Count);
    }

    private static IEnumerable<ClipEntry> Numbers(SpokenNumberLanguage language)
    {
        foreach (var (baseValue, multiplier) in SpokenNumber.AllThrows)
        {
            yield return new ClipEntry(SpokenNumber.ClipName(baseValue, multiplier, language), SpokenNumber.Text(baseValue, multiplier));
        }

        yield return new ClipEntry(SpokenNumber.TripleMissClipName(language), SpokenNumber.TripleMissText);
    }

    /// <summary>Les phrases d'une personnalité, et celles du repli générique dites avec sa voix.</summary>
    private static IEnumerable<ClipEntry> Phrases(PlayerPersona persona)
    {
        var name = persona.SpokenName(DisplayName(persona));
        foreach (var moment in AnnounceMomentExtensions.All)
        {
            var phrases = persona.PhrasesFor(moment);
            if (phrases.Count == 0) phrases = PlayerPersonas.DefaultPersona().PhrasesFor(moment);
            for (var index = 0; index < phrases.Count; index++)
            {
                yield return new ClipEntry(
                    PlayerPersona.ClipName(persona.Key, moment, index + 1),
                    phrases[index].Text.Replace("{nom}", name, StringComparison.Ordinal));
            }
        }
    }

    private static string DisplayName(PlayerPersona persona) =>
        persona == PlayerPersonas.DefaultPersona() ? "le joueur" : char.ToUpperInvariant(persona.Key[0]) + persona.Key[1..];

    private static string LabelOf(GameSound sound) => sound switch
    {
        GameSound.DartThrow => "Fléchette plantée",
        GameSound.DartMiss => "Fléchette ratée",
        GameSound.Triple => "Triple",
        GameSound.Bull => "Bull",
        GameSound.Bust => "Bust",
        GameSound.TurnChange => "Changement de joueur",
        GameSound.Undo => "Annulation",
        GameSound.BecameKiller => "Devient Killer",
        GameSound.Eliminated => "Élimination",
        GameSound.Victory => "Victoire",
        _ => throw new ArgumentOutOfRangeException(nameof(sound), sound, null),
    };
}
