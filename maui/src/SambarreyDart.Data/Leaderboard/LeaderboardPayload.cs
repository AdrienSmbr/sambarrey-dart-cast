using SambarreyDart.Data.Stats;
using SambarreyDart.Domain.Common;

namespace SambarreyDart.Data.Leaderboard;

/// <summary>
/// Ce que la tablette écrit dans le document <c>leaderboard/current</c>.
///
/// C'est un contrat avec du code qui vit ailleurs : <c>leaderboard/app.js</c> lit ces
/// noms de champs tels quels. Renommer ou retirer une clé ici casse la page web
/// en silence : l'app continuera de publier, la page n'affichera plus rien.
/// D'où la séparation d'avec la publication (qui, elle, parle à Firestore) :
/// la forme du message, elle, est vérifiée par <c>LeaderboardPayloadTest</c>.
///
/// Les valeurs ne sont que des <c>string</c>, <c>long</c>, <c>double</c>, des listes
/// (<c>List&lt;object?&gt;</c>) et des dictionnaires (<c>Dictionary&lt;string, object?&gt;</c>)
/// de ces mêmes types : ce que le convertisseur vers Firestore sait écrire.
/// Les entiers partent en <c>long</c> et les moyennes en <c>double</c>, comme le
/// faisait le SDK Firestore d'Android avec les <c>Int</c> et <c>Float</c> de Kotlin.
/// </summary>
public static class LeaderboardPayload
{
    /// <summary>
    /// La liste <c>players</c> du document, dans l'ordre du classement.
    /// </summary>
    /// <param name="stats">Le classement tel qu'il sort de la base, déjà trié.</param>
    /// <param name="numberHits">
    /// Décompte brut des chiffres touchés, tous joueurs confondus. Le palmarès est
    /// calculé ici, par <see cref="FavoriteNumbers"/>, et non dans le navigateur :
    /// c'est le même classement que la fiche de la tablette, à la règle de départage près.
    /// </param>
    public static IReadOnlyList<IReadOnlyDictionary<string, object?>> Players(
        IReadOnlyList<PlayerStatAggregate> stats,
        IReadOnlyList<PlayerNumberHits>? numberHits = null)
    {
        IReadOnlyList<PlayerNumberHits> hits = numberHits ?? [];
        var players = new List<IReadOnlyDictionary<string, object?>>();
        foreach (var player in stats)
        {
            // Comme côté app (écran Classement) : une fiche jamais jouée n'a rien à
            // faire dans un classement, et l'ordre de la requête SQL fait déjà foi.
            if (player.GamesPlayed <= 0) continue;
            players.Add(ToMap(player, FavoriteNumbers.TopFor(hits, player.PlayerId)));
        }

        return players;
    }

    private static Dictionary<string, object?> ToMap(
        PlayerStatAggregate p,
        IReadOnlyList<PlayerNumberHits> topNumbers) => new()
    {
        ["name"] = p.Name,
        // Même conversion AARRGGBB -> #RRGGBB que pour la télé : la page web
        // attend du CSS, pas le format couleur Android.
        ["avatarColorHex"] = ColorHex.WebColor(p.AvatarColorHex),
        ["gamesPlayed"] = (long)p.GamesPlayed,
        ["totalWins"] = (long)p.TotalWins,
        ["winRatio"] = (double)p.WinRatio,
        ["firstPlaces"] = (long)p.FirstPlaces,
        ["secondPlaces"] = (long)p.SecondPlaces,
        ["thirdPlaces"] = (long)p.ThirdPlaces,
        ["podiumFinishes"] = (long)p.PodiumFinishes,
        ["podiumPoints"] = (long)p.PodiumPoints,
        // Détail par mode : même répartition que l'onglet « Détail par mode »
        // de l'app, pour que la page web propose la même deuxième vue plutôt
        // que le seul podium.
        ["x01Wins"] = (long)p.X01Wins,
        ["cricketWins"] = (long)p.CricketWins,
        ["killerWins"] = (long)p.KillerWins,
        ["duoWins"] = (long)p.DuoWins,
        ["duoGamesPlayed"] = (long)p.DuoGamesPlayed,

        // Tout ce qui suit n'alimente que la fiche joueur, ouverte au clic sur
        // la page web comme sur la tablette. Les valeurs dérivées (moyennes,
        // ratios) sont calculées ici plutôt que dans le navigateur : la page ne
        // doit connaître aucune règle de calcul, sinon la même statistique
        // finit par diverger entre l'app et le web.
        ["duoWinRatio"] = (double)p.DuoWinRatio,
        ["duoPartners"] = (long)p.DuoPartners,

        ["x01TotalThrows"] = (long)p.X01TotalThrows,
        ["x01PPD"] = (double)p.X01PPD,
        ["x01PPR"] = (double)p.X01PPR,
        ["bestDartScore"] = (long)p.BestDartScore,
        ["bestTurnScore"] = (long)p.BestTurnScore,
        ["x01TripleCount"] = (long)p.X01TripleCount,
        ["x01DoubleCount"] = (long)p.X01DoubleCount,
        ["x01ZeroThrows"] = (long)p.X01ZeroThrows,
        ["x01ZeroRatio"] = (double)p.X01ZeroRatio,
        ["x01EmptyTurns"] = (long)p.X01EmptyTurns,
        ["x01Busts"] = (long)p.X01Busts,

        ["cricketTotalHits"] = (long)p.CricketTotalHits,
        ["cricketTriples"] = (long)p.CricketTriples,
        ["cricketDoubles"] = (long)p.CricketDoubles,
        ["cricketEmptyTurns"] = (long)p.CricketEmptyTurns,
        ["cricketUsefulHits"] = (long)p.CricketUsefulHits,
        ["cricketEmptyTurnRatio"] = (double)p.CricketEmptyTurnRatio,

        ["killerTotalThrows"] = (long)p.KillerTotalThrows,
        ["killerEmptyTurns"] = (long)p.KillerEmptyTurns,
        ["killerEmptyTurnRatio"] = (double)p.KillerEmptyTurnRatio,
        ["killerEliminations"] = (long)p.KillerEliminations,
        ["killerTimesEliminated"] = (long)p.KillerTimesEliminated,
        ["killerEliminationRatio"] = (double)p.KillerEliminationRatio,

        // Précision et chiffres favoris : le troisième volet de la fiche,
        // ajouté en même temps des deux côtés. Une clé manquante ne casse rien
        // (la page affiche 0), mais la page cesserait de dire la même chose que
        // la tablette, ce qui est plus difficile à voir.
        ["totalDarts"] = (long)p.TotalDarts,
        ["currentWinStreak"] = (long)p.CurrentWinStreak,
        ["favoriteNumber"] = (long)p.FavoriteNumber,
        ["favoriteNumberHits"] = (long)p.FavoriteNumberHits,
        ["favoriteNumberRatio"] = (double)p.FavoriteNumberRatio,
        ["bullHits"] = (long)p.BullHits,
        ["doubleBullHits"] = (long)p.DoubleBullHits,
        // Une liste d'objets et non une carte : Firestore ne garantit pas
        // l'ordre des clés d'un objet, et c'est l'ordre qui fait le palmarès.
        ["topNumbers"] = TopNumbers(topNumbers),

        ["x01Turns100Plus"] = (long)p.X01Turns100Plus,
        ["x01Turns140Plus"] = (long)p.X01Turns140Plus,
        ["x01Turns180"] = (long)p.X01Turns180,
        ["x01TripleTwenty"] = (long)p.X01TripleTwenty,
        ["x01BestCheckout"] = (long)p.X01BestCheckout,
        ["x01FastestWinDarts"] = (long)p.X01FastestWinDarts,

        ["cricketFavoriteTarget"] = (long)p.CricketFavoriteTarget,
        ["cricketFavoriteTargetHits"] = (long)p.CricketFavoriteTargetHits,
        ["cricketAccuracy"] = (double)p.CricketAccuracy,

        ["killerOwnHits"] = (long)p.KillerOwnHits,
        ["killerHitsOnOpponents"] = (long)p.KillerHitsOnOpponents,
        ["killerUsefulThrows"] = (long)p.KillerUsefulThrows,
        ["killerAccuracy"] = (double)p.KillerAccuracy,
    };

    private static List<object?> TopNumbers(IReadOnlyList<PlayerNumberHits> topNumbers)
    {
        var list = new List<object?>(topNumbers.Count);
        foreach (var number in topNumbers)
        {
            list.Add(new Dictionary<string, object?>
            {
                ["value"] = (long)number.BaseValue,
                ["hits"] = (long)number.Hits,
            });
        }

        return list;
    }
}
