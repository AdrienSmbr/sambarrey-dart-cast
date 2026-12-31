using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Training;
using SambarreyDart.Presentation.Common;

namespace SambarreyDart.Presentation.Training;

/// <summary>Le palier du joueur et ce qui reste à faire pour le suivant, prêt à afficher.</summary>
/// <param name="Average">Moyenne à trois fléchettes du dernier test.</param>
/// <param name="NextPercent">
/// Chemin parcouru entre le palier atteint et le suivant, en pourcentage ; null au sommet. Il se lit
/// entre deux paliers et non depuis zéro, sinon chaque passage paraîtrait minuscule.
/// </param>
/// <param name="NextText">Ce qu'il manque de moyenne pour changer de palier.</param>
public sealed record SkillCard(
    string Level,
    string LevelDescription,
    string Average,
    double? NextPercent,
    string NextText,
    string Doubles,
    string FocusLabel,
    string FocusAdvice)
{
    public static SkillCard From(TrainingSessionEntity test)
    {
        var result = new SkillTestResult(
            ScoringDarts: test.DartsThrown,
            ScoringPoints: test.PointsScored,
            DoubleAttempts: test.Attempts,
            DoubleHits: test.Hits);
        var level = result.Level;
        var average = result.ThreeDartAverage;

        double? percent = null;
        var nextText = "Palier maximum atteint.";
        if (SkillLevels.Next(level) is { } next)
        {
            var span = next.MinAverage() - level.MinAverage();
            percent = Math.Clamp((average - level.MinAverage()) / span, 0.0, 1.0) * 100;
            nextText = $"Encore {FrenchNumber.Format(next.MinAverage() - average, 1)} de moyenne pour passer {next.Label()}.";
        }

        return new SkillCard(
            level.Label(),
            level.Description(),
            FrenchNumber.Format(average, 1),
            percent,
            nextText,
            $"Doubles touchés : {FrenchNumber.Format(result.DoubleRatio, 0)} %",
            result.Advice.Label(),
            result.Advice.Advice());
    }
}

/// <summary>Une séance passée, sur une ligne.</summary>
public sealed record SessionRow(long Id, string Label, string Date, string Summary)
{
    public static SessionRow From(TrainingSessionEntity session) => new(
        session.Id,
        session.Kind.Label(),
        session.EndedAt is { } endedAt ? FrenchDateFormat.SessionDate(endedAt) : "",
        SummaryOf(session));

    /// <summary>Le chiffre qui résume une séance, choisi selon ce que l'exercice mesure.</summary>
    private static string SummaryOf(TrainingSessionEntity session) =>
        session.Kind.IsAverageBased() ? $"{FrenchNumber.Format(session.ThreeDartAverage, 1)} de moy."
        : session.Kind.LowerIsBetter() ? $"{session.Score} fléchettes"
        : session.Kind == TrainingKind.Bobs27 ? $"{session.Score} pts"
        : $"{session.Hits} / {session.Attempts}";
}

/// <summary>Le bilan d'entraînement d'un joueur, calculé une fois et affiché tel quel.</summary>
/// <param name="Skill">Son dernier test de niveau, ou null s'il n'en a passé aucun.</param>
/// <param name="Records">Ce qu'il y a à battre ; un exercice jamais joué n'y figure pas.</param>
public sealed record TrainingProfile(
    PlayerEntity Player,
    SkillCard? Skill,
    IReadOnlyList<DrillStat> Records,
    IReadOnlyList<SessionRow> Sessions);
