namespace SambarreyDart.Domain.Entities;

/// <summary>Les exercices d'entraînement solo, chacun avec sa façon de se noter.</summary>
public enum TrainingKind
{
    SkillTest,
    Scoring20,
    AroundTheClock,
    Bobs27,
    Checkout,
}

public static class TrainingKindExtensions
{
    public static string Label(this TrainingKind kind) => kind switch
    {
        TrainingKind.SkillTest => "Test de niveau",
        TrainingKind.Scoring20 => "Entraînement au 20",
        TrainingKind.AroundTheClock => "Autour de l'horloge",
        TrainingKind.Bobs27 => "Bob's 27",
        TrainingKind.Checkout => "Finitions",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static string Description(this TrainingKind kind) => kind switch
    {
        TrainingKind.SkillTest => "Dix volées sur le 20, puis vingt fléchettes sur les doubles. Donne votre moyenne et votre palier.",
        TrainingKind.Scoring20 => "Des volées sur le 20, pour faire monter la moyenne. C'est l'exercice qui compte le plus.",
        TrainingKind.AroundTheClock => "Toucher 1, 2, 3… jusqu'au 20 puis le bull. Se note au nombre de fléchettes.",
        TrainingKind.Bobs27 => "Les doubles dans l'ordre, en partant de 27 points. Rater coûte des points : le jeu de la pression.",
        TrainingKind.Checkout => "Un score à finir en trois fléchettes, tiré au hasard. Pour apprendre à construire ses fins de partie.",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>Vrai quand la performance se lit sur une moyenne, pas sur un total.</summary>
    public static bool IsAverageBased(this TrainingKind kind) =>
        kind is TrainingKind.SkillTest or TrainingKind.Scoring20;

    /// <summary>Vrai quand un score bas est un bon score (moins de fléchettes = mieux).</summary>
    public static bool LowerIsBetter(this TrainingKind kind) => kind == TrainingKind.AroundTheClock;

    /// <summary>Nom persisté en base (colonne <c>training_sessions.kind</c>), identique à l'app Android.</summary>
    public static string StorageName(this TrainingKind kind) => kind switch
    {
        TrainingKind.SkillTest => "SKILL_TEST",
        TrainingKind.Scoring20 => "SCORING_20",
        TrainingKind.AroundTheClock => "AROUND_THE_CLOCK",
        TrainingKind.Bobs27 => "BOBS_27",
        TrainingKind.Checkout => "CHECKOUT",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static TrainingKind ParseTrainingKind(string storageName) => storageName switch
    {
        "SKILL_TEST" => TrainingKind.SkillTest,
        "SCORING_20" => TrainingKind.Scoring20,
        "AROUND_THE_CLOCK" => TrainingKind.AroundTheClock,
        "BOBS_27" => TrainingKind.Bobs27,
        "CHECKOUT" => TrainingKind.Checkout,
        _ => throw new ArgumentException($"Exercice inconnu : {storageName}", nameof(storageName)),
    };
}

/// <summary>
/// Table <c>training_sessions</c> : une séance d'entraînement.
/// <c>EndedAt</c> nul = séance abandonnée en cours de route : elle ne compte ni dans la progression
/// ni dans les records.
/// </summary>
public sealed record TrainingSessionEntity
{
    public long Id { get; init; }
    public long PlayerId { get; init; }
    public TrainingKind Kind { get; init; }
    public long StartedAt { get; init; } = Timestamps.Now();
    public long? EndedAt { get; init; }

    /// <summary>Score final, au sens de l'exercice : points, fléchettes, ou total Bob's 27.</summary>
    public int Score { get; init; }
    public int DartsThrown { get; init; }

    /// <summary>Points marqués, pour les exercices qui se notent à la moyenne.</summary>
    public int PointsScored { get; init; }

    /// <summary>Cibles touchées et cibles tentées : la précision, quel que soit l'exercice.</summary>
    public int Hits { get; init; }
    public int Attempts { get; init; }

    /// <summary>Moyenne à trois fléchettes de la séance, la mesure de référence.</summary>
    public double ThreeDartAverage => DartsThrown > 0 ? PointsScored * 3.0 / DartsThrown : 0.0;

    /// <summary>Part des cibles touchées, en pourcentage.</summary>
    public double HitRatio => Attempts > 0 ? Hits * 100.0 / Attempts : 0.0;

    public bool IsFinished => EndedAt != null;
}
