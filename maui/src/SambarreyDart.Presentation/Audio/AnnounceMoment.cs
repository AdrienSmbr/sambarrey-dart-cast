namespace SambarreyDart.Presentation.Audio;

/// <summary>Situation de jeu à commenter. Sert de clé pour choisir la bonne phrase.</summary>
public enum AnnounceMoment
{
    /// <summary>Début de tour.</summary>
    TurnStart,

    /// <summary>Belle fléchette : triple, bull, ou grosse valeur.</summary>
    GoodThrow,

    /// <summary>Fléchette quelconque.</summary>
    NormalThrow,

    /// <summary>Fléchette ratée (0) ou sans effet.</summary>
    WeakThrow,

    /// <summary>Volée à plus de 70 au X01, ou triple/bull au Cricket.</summary>
    GoodTurn,

    /// <summary>Volée à 10 ou moins au X01.</summary>
    BadTurn,

    /// <summary>Tour à vide : les 3 fléchettes n'ont rien rapporté.</summary>
    EmptyTurn,

    /// <summary>Dépassement du score au X01.</summary>
    Bust,

    Victory,
    Eliminated,
    BecameKiller,
}

public static class AnnounceMomentExtensions
{
    /// <summary>Tous les moments, dans l'ordre de déclaration.</summary>
    public static IReadOnlyList<AnnounceMoment> All { get; } =
    [
        AnnounceMoment.TurnStart,
        AnnounceMoment.GoodThrow,
        AnnounceMoment.NormalThrow,
        AnnounceMoment.WeakThrow,
        AnnounceMoment.GoodTurn,
        AnnounceMoment.BadTurn,
        AnnounceMoment.EmptyTurn,
        AnnounceMoment.Bust,
        AnnounceMoment.Victory,
        AnnounceMoment.Eliminated,
        AnnounceMoment.BecameKiller,
    ];

    /// <summary>
    /// Segment du moment dans le nom d'un clip de voix (« turn_start »). Doit correspondre exactement
    /// aux noms de fichiers documentés dans le script d'enregistrement.
    /// </summary>
    public static string ClipSegment(this AnnounceMoment moment) => moment switch
    {
        AnnounceMoment.TurnStart => "turn_start",
        AnnounceMoment.GoodThrow => "good_throw",
        AnnounceMoment.NormalThrow => "normal_throw",
        AnnounceMoment.WeakThrow => "weak_throw",
        AnnounceMoment.GoodTurn => "good_turn",
        AnnounceMoment.BadTurn => "bad_turn",
        AnnounceMoment.EmptyTurn => "empty_turn",
        AnnounceMoment.Bust => "bust",
        AnnounceMoment.Victory => "victory",
        AnnounceMoment.Eliminated => "eliminated",
        AnnounceMoment.BecameKiller => "became_killer",
        _ => throw new ArgumentOutOfRangeException(nameof(moment), moment, null),
    };
}
