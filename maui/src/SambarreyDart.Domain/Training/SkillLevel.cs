namespace SambarreyDart.Domain.Training;

/// <summary>
/// Niveau d'un joueur, lu sur sa moyenne à trois fléchettes.
///
/// Les paliers ne sont pas inventés : c'est l'échelle que le monde des fléchettes
/// emploie pour se situer, du joueur de pub au circuit professionnel. Les garder
/// tels quels permet à quelqu'un qui se renseigne ailleurs de retrouver le même
/// vocabulaire, au lieu d'un barème maison qui ne voudrait rien dire hors de
/// cette app.
/// </summary>
public enum SkillLevel
{
    Beginner,
    Amateur,
    Club,
    County,
    Elite,
    Pro,
}

public static class SkillLevels
{
    /// <summary>Les paliers, du plus bas au plus haut.</summary>
    public static IReadOnlyList<SkillLevel> All { get; } =
        [SkillLevel.Beginner, SkillLevel.Amateur, SkillLevel.Club, SkillLevel.County, SkillLevel.Elite, SkillLevel.Pro];

    /// <summary>Moyenne à trois fléchettes à partir de laquelle le palier est atteint.</summary>
    public static double MinAverage(this SkillLevel level) => level switch
    {
        SkillLevel.Beginner => 0.0,
        SkillLevel.Amateur => 30.0,
        SkillLevel.Club => 46.0,
        SkillLevel.County => 56.0,
        SkillLevel.Elite => 71.0,
        SkillLevel.Pro => 86.0,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, null),
    };

    public static string Label(this SkillLevel level) => level switch
    {
        SkillLevel.Beginner => "Débutant",
        SkillLevel.Amateur => "Amateur",
        SkillLevel.Club => "Joueur de club",
        SkillLevel.County => "Confirmé",
        SkillLevel.Elite => "Avancé",
        SkillLevel.Pro => "Professionnel",
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, null),
    };

    public static string Description(this SkillLevel level) => level switch
    {
        SkillLevel.Beginner => "On apprend à toucher la cible régulièrement.",
        SkillLevel.Amateur => "Le 20 rentre de temps en temps, la volée reste irrégulière.",
        SkillLevel.Club => "Niveau d'un bon joueur de bar : le 20 est visé, pas subi.",
        SkillLevel.County => "Niveau championnat régional : les triples arrivent.",
        SkillLevel.Elite => "Niveau circuit amateur : les doubles se ferment vite.",
        SkillLevel.Pro => "Niveau tournoi professionnel.",
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, null),
    };

    /// <summary>Le palier atteint par <paramref name="average"/>, le plus élevé dont le seuil est franchi.</summary>
    /// <exception cref="InvalidOperationException">Moyenne négative ou indéfinie : aucun palier n'est atteint.</exception>
    public static SkillLevel Of(double average)
    {
        for (var index = All.Count - 1; index >= 0; index--)
        {
            if (average >= All[index].MinAverage()) return All[index];
        }

        throw new InvalidOperationException($"Aucun palier pour la moyenne {average}.");
    }

    /// <summary>
    /// Le palier suivant, ou null quand on est déjà au sommet.
    ///
    /// Sert à afficher ce qui reste à gagner : « encore 4 points de moyenne
    /// pour passer Confirmé » motive davantage qu'un palier seul.
    /// </summary>
    public static SkillLevel? Next(SkillLevel level)
    {
        var index = (int)level + 1;
        return index >= 0 && index < All.Count ? All[index] : null;
    }
}
