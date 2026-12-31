namespace SambarreyDart.Presentation.Audio;

/// <summary>
/// Effets sonores courts de la partie.
///
/// Les fichiers sont résolus par nom au moment de la lecture (voir <see cref="GameSoundExtensions.ResourceName"/>) :
/// un effet dont le fichier n'existe pas encore est simplement ignoré, ce qui permet d'ajouter les
/// sons au fur et à mesure sans toucher au code.
/// </summary>
public enum GameSound
{
    DartThrow,
    DartMiss,
    Triple,
    Bull,
    Bust,
    TurnChange,
    Undo,
    BecameKiller,
    Eliminated,
    Victory,
}

public static class GameSoundExtensions
{
    /// <summary>Tous les effets, dans l'ordre de déclaration.</summary>
    public static IReadOnlyList<GameSound> All { get; } =
    [
        GameSound.DartThrow,
        GameSound.DartMiss,
        GameSound.Triple,
        GameSound.Bull,
        GameSound.Bust,
        GameSound.TurnChange,
        GameSound.Undo,
        GameSound.BecameKiller,
        GameSound.Eliminated,
        GameSound.Victory,
    ];

    /// <summary>Nom du clip attendu, sans extension.</summary>
    public static string ResourceName(this GameSound sound) => sound switch
    {
        GameSound.DartThrow => "sfx_dart_throw",
        GameSound.DartMiss => "sfx_dart_miss",
        GameSound.Triple => "sfx_triple",
        GameSound.Bull => "sfx_bull",
        GameSound.Bust => "sfx_bust",
        GameSound.TurnChange => "sfx_turn_change",
        GameSound.Undo => "sfx_undo",
        GameSound.BecameKiller => "sfx_became_killer",
        // `sfx_death` et non `sfx_eliminated` : c'est le nom du fichier fourni, et
        // le renommer pour coller au motif ferait perdre le lien avec l'original.
        GameSound.Eliminated => "sfx_death",
        GameSound.Victory => "sfx_victory",
        _ => throw new ArgumentOutOfRangeException(nameof(sound), sound, null),
    };
}
