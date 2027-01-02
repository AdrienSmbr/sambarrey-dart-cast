namespace SambarreyDart.Data.Stats;

/// <summary>
/// Le palmarès des chiffres d'un joueur : ceux qu'il touche le plus souvent.
///
/// Le tri vit ici et non dans la requête SQL parce que la même liste alimente
/// plusieurs affichages (la fiche de la tablette, le téléphone, la page web) et
/// qu'un palmarès qui ne serait pas le même partout ferait douter de tous.
/// </summary>
public static class FavoriteNumbers
{
    /// <summary>Combien de chiffres on montre : au-delà, la queue de liste ne dit plus rien.</summary>
    public const int TopCount = 6;

    /// <summary>
    /// Les chiffres les plus touchés par <paramref name="playerId"/>, du plus au moins fréquent.
    ///
    /// À égalité de fléchettes, le plus grand chiffre passe devant : un
    /// départage arbitraire, mais stable, sans quoi deux chiffres à égalité
    /// échangeraient leurs places d'un affichage à l'autre.
    /// </summary>
    public static IReadOnlyList<PlayerNumberHits> TopFor(
        IEnumerable<PlayerNumberHits> hits,
        long playerId,
        int limit = TopCount) =>
        hits
            .Where(it => it.PlayerId == playerId && it.Hits > 0)
            .OrderByDescending(it => it.Hits)
            .ThenByDescending(it => it.BaseValue)
            .Take(limit)
            .ToList();

    /// <summary>Regroupe le décompte brut par joueur, chacun déjà classé.</summary>
    public static IReadOnlyDictionary<long, IReadOnlyList<PlayerNumberHits>> ByPlayer(
        IReadOnlyList<PlayerNumberHits> hits,
        int limit = TopCount)
    {
        var byPlayer = new Dictionary<long, IReadOnlyList<PlayerNumberHits>>();
        foreach (var playerId in hits.Select(it => it.PlayerId).Distinct())
        {
            byPlayer[playerId] = TopFor(hits, playerId, limit);
        }

        return byPlayer;
    }
}
