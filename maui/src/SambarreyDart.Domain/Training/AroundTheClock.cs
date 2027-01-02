namespace SambarreyDart.Domain.Training;

/// <summary>
/// Autour de l'horloge : toucher 1, 2, 3… jusqu'à 20, puis le bull.
///
/// L'exercice ne se note pas en points mais en nombre de fléchettes pour
/// boucler le tour : c'est la seule mesure qui progresse visiblement d'une
/// séance à l'autre. On avance dès que la cible est touchée, quel que soit le
/// multiplicateur : la précision se travaille en visant, pas en comptant les
/// simples et les doubles séparément.
/// </summary>
public static class AroundTheClock
{
    public const int BullTarget = 25;

    public static IReadOnlyList<int> Targets { get; } = [.. Enumerable.Range(1, 20), BullTarget];

    /// <summary>Nombre de cibles à passer pour boucler un tour complet.</summary>
    public static int TargetCount => Targets.Count;

    /// <summary>
    /// Une appréciation du tour, à titre indicatif.
    ///
    /// Le minimum théorique est de 21 fléchettes (une par cible), ce que
    /// personne n'atteint. Les paliers situent une performance sans prétendre à
    /// une science : ils servent à savoir si la séance était bonne, pas à classer
    /// un joueur, c'est le rôle du test de niveau.
    /// </summary>
    public static string Rating(int darts) =>
        darts <= 40 ? "Excellent"
        : darts <= 60 ? "Très bon"
        : darts <= 90 ? "Bon"
        : darts <= 130 ? "Correct"
        : "À retravailler";
}
