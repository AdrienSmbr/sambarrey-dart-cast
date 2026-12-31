namespace SambarreyDart.Domain.Training;

/// <summary>
/// Bob's 27, tel que Bob Anderson l'a posé.
///
/// On part de 27 points et on fait les doubles dans l'ordre, du double 1 au
/// double 20, puis le bull. Trois fléchettes par cible : chaque double touché
/// rapporte sa valeur (double 6 = 12 points), et une cible manquée des trois
/// fléchettes retire cette même valeur.
///
/// Tomber à zéro ou en dessous met fin à la partie : c'est là tout l'intérêt du
/// jeu. Le double 1 ne coûte que 2 points, le double 20 en coûte 40 : la
/// pression monte exactement comme en fin de partie réelle, ce qu'un simple
/// décompte de réussites ne reproduit pas.
/// </summary>
public static class Bobs27
{
    public const int StartingScore = 27;

    /// <summary>Le bull compte comme un double 25 : 50 points touché, 50 perdus sinon.</summary>
    public const int BullTarget = 25;

    /// <summary>Les cibles dans l'ordre : doubles 1 à 20, puis le bull.</summary>
    public static IReadOnlyList<int> Targets { get; } = [.. Enumerable.Range(1, 20), BullTarget];

    /// <summary>Ce que rapporte (ou coûte) une cible : la valeur de son double.</summary>
    public static int PointsFor(int target) => target * 2;

    /// <summary>Le score après une cible.</summary>
    /// <param name="score">Le score avant la cible.</param>
    /// <param name="target">La cible jouée.</param>
    /// <param name="hits">Nombre de fléchettes ayant touché le double, sur trois.</param>
    public static int ScoreAfter(int score, int target, int hits)
    {
        var value = PointsFor(target);
        return hits > 0 ? score + value * hits : score - value;
    }

    /// <summary>Zéro ou moins : la partie s'arrête là, c'est la règle.</summary>
    public static bool IsBust(int score) => score <= 0;
}
