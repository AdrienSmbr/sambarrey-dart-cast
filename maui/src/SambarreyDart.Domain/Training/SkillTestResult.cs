namespace SambarreyDart.Domain.Training;

/// <summary>
/// Résultat du test de niveau.
///
/// Le test mesure deux choses distinctes, et c'est volontaire : marquer (viser
/// gros, pour faire descendre le score) et finir (viser un double précis). Un
/// joueur peut être bon à l'un et mauvais à l'autre, c'est même le cas le plus
/// courant, et une note unique masquerait exactement ce qu'il faut travailler.
/// </summary>
/// <param name="ScoringDarts">Fléchettes lancées dans la manche de marque.</param>
/// <param name="ScoringPoints">Points marqués sur ces fléchettes.</param>
/// <param name="DoubleAttempts">Fléchettes lancées sur les doubles.</param>
/// <param name="DoubleHits">Doubles réellement touchés.</param>
public sealed record SkillTestResult(
    int ScoringDarts,
    int ScoringPoints,
    int DoubleAttempts,
    int DoubleHits)
{
    /// <summary>En dessous, les doubles coûtent des parties : c'est là qu'est le retard.</summary>
    private const double WeakDoubleRatio = 15.0;

    /// <summary>Au-dessus, la marque suit : le retard n'est plus là.</summary>
    private const double SolidScoringAverage = 45.0;

    /// <summary>Moyenne par fléchette : c'est elle qui sert de base à tout le reste.</summary>
    public double PointsPerDart => ScoringDarts > 0 ? (double)ScoringPoints / ScoringDarts : 0.0;

    /// <summary>
    /// Moyenne à trois fléchettes, la mesure de référence aux fléchettes.
    ///
    /// C'est le chiffre qu'annoncent les retransmissions et celui sur lequel
    /// s'appuient les paliers de <see cref="SkillLevel"/> : on le calcule donc plutôt que la
    /// seule moyenne par fléchette, qui ne se compare à rien.
    /// </summary>
    public double ThreeDartAverage => PointsPerDart * 3;

    /// <summary>Part des doubles touchés, en pourcentage.</summary>
    public double DoubleRatio => DoubleAttempts > 0 ? DoubleHits * 100.0 / DoubleAttempts : 0.0;

    public SkillLevel Level => SkillLevels.Of(ThreeDartAverage);

    /// <summary>
    /// Ce qu'il faut travailler en priorité.
    ///
    /// Un joueur qui marque bien mais ne ferme pas perd ses parties dans les
    /// derniers points ; l'inverse ne les atteint jamais. Le conseil compare donc
    /// les deux mesures entre elles plutôt que de commenter la plus faible dans
    /// l'absolu.
    /// </summary>
    public TrainingFocus Advice =>
        DoubleAttempts == 0 || ScoringDarts == 0 ? TrainingFocus.Balanced
        : DoubleRatio < WeakDoubleRatio && ThreeDartAverage >= SolidScoringAverage ? TrainingFocus.Doubles
        : DoubleRatio >= WeakDoubleRatio && ThreeDartAverage < SolidScoringAverage ? TrainingFocus.Scoring
        : TrainingFocus.Balanced;
}
