using SambarreyDart.Data.Leaderboard;
using SambarreyDart.Data.Stats;

namespace SambarreyDart.Data.Tests.Leaderboard;

/// <summary>
/// Garde-fou sur le contrat avec la page web du classement.
///
/// <c>leaderboard/app.js</c> lit ces champs par leur nom : si l'un disparaît ou change
/// de nom côté app, la page se vide sans la moindre erreur visible. Ce test
/// échoue à la place.
/// </summary>
public class LeaderboardPayloadTest
{
    private static PlayerStatAggregate Stats(
        string name,
        int gamesPlayed = 4,
        int totalWins = 2,
        int firstPlaces = 2,
        int secondPlaces = 1,
        int thirdPlaces = 1,
        string colorHex = "#FF7E57C2",
        long playerId = 1) => new()
    {
        PlayerId = playerId,
        Name = name,
        AvatarColorHex = colorHex,
        GamesPlayed = gamesPlayed,
        TotalWins = totalWins,
        FirstPlaces = firstPlaces,
        SecondPlaces = secondPlaces,
        ThirdPlaces = thirdPlaces,
    };

    private static IReadOnlyDictionary<string, object?> Single(
        PlayerStatAggregate stats,
        IReadOnlyList<PlayerNumberHits>? numberHits = null) =>
        Assert.Single(LeaderboardPayload.Players([stats], numberHits));

    private static double Number(IReadOnlyDictionary<string, object?> entry, string key) =>
        Assert.IsType<double>(entry[key]);

    /// <summary>Les noms lus tels quels par leaderboard/app.js, dans l'ordre où l'ancienne app les écrivait.
    /// Changer l'un d'eux ici impose de changer la page web dans le même mouvement.</summary>
    private static readonly string[] PublishedKeys =
    [
        "name", "avatarColorHex", "gamesPlayed", "totalWins", "winRatio",
        "firstPlaces", "secondPlaces", "thirdPlaces", "podiumFinishes", "podiumPoints",
        "x01Wins", "cricketWins", "killerWins", "duoWins", "duoGamesPlayed",
        // Fiche joueur, ouverte au clic sur la page web.
        "duoWinRatio", "duoPartners",
        "x01TotalThrows", "x01PPD", "x01PPR", "bestDartScore", "bestTurnScore",
        "x01TripleCount", "x01DoubleCount", "x01ZeroThrows", "x01ZeroRatio",
        "x01EmptyTurns", "x01Busts",
        "cricketTotalHits", "cricketTriples", "cricketDoubles",
        "cricketEmptyTurns", "cricketUsefulHits", "cricketEmptyTurnRatio",
        "killerTotalThrows", "killerEmptyTurns", "killerEmptyTurnRatio",
        "killerEliminations", "killerTimesEliminated", "killerEliminationRatio",
        // Troisième volet de la fiche : chiffres favoris, records, précision.
        "totalDarts", "currentWinStreak",
        "favoriteNumber", "favoriteNumberHits", "favoriteNumberRatio",
        "bullHits", "doubleBullHits", "topNumbers",
        "x01Turns100Plus", "x01Turns140Plus", "x01Turns180",
        "x01TripleTwenty", "x01BestCheckout", "x01FastestWinDarts",
        "cricketFavoriteTarget", "cricketFavoriteTargetHits", "cricketAccuracy",
        "killerOwnHits", "killerHitsOnOpponents", "killerUsefulThrows", "killerAccuracy",
    ];

    [Fact]
    public void Chaque_champ_lu_par_la_page_web_est_publie()
    {
        var entry = Single(Stats("Adrien"));

        Assert.Equal(PublishedKeys.ToHashSet(), entry.Keys.ToHashSet());
    }

    [Fact]
    public void Les_chiffres_favoris_sont_publies_deja_classes()
    {
        var entry = Single(
            Stats("Adrien") with { TotalDarts = 12, FavoriteNumber = 20, FavoriteNumberHits = 6 },
            numberHits:
            [
                new PlayerNumberHits(PlayerId: 1, BaseValue: 5, Hits: 2),
                new PlayerNumberHits(PlayerId: 1, BaseValue: 20, Hits: 6),
                // Un autre joueur, qui n'a rien à faire dans cette fiche.
                new PlayerNumberHits(PlayerId: 2, BaseValue: 19, Hits: 99),
            ]);

        // La page web affiche la liste telle quelle : c'est ici qu'on classe,
        // pas dans le navigateur, sinon les deux palmarès finiraient par différer.
        var topNumbers = Assert.IsAssignableFrom<IReadOnlyList<object?>>(entry["topNumbers"]);
        Assert.Equal(2, topNumbers.Count);
        var first = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(topNumbers[0]);
        var second = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(topNumbers[1]);
        Assert.Equal(["value", "hits"], first.Keys);
        Assert.Equal(20L, first["value"]);
        Assert.Equal(6L, first["hits"]);
        Assert.Equal(["value", "hits"], second.Keys);
        Assert.Equal(5L, second["value"]);
        Assert.Equal(2L, second["hits"]);
        // 6 fléchettes sur 12 parties sur le 20.
        Assert.Equal(50.0, Number(entry, "favoriteNumberRatio"), 0.001);
    }

    [Fact]
    public void La_fiche_recoit_des_moyennes_calculees_jamais_des_compteurs_bruts_a_diviser()
    {
        var entry = Single(Stats("Adrien") with
        {
            X01ScoredPoints = 1000,
            X01TotalThrows = 50,
            X01ZeroThrows = 5,
            CricketTotalHits = 30,
            CricketEmptyTurns = 2,
            CricketUsefulHits = 21,
            KillerTotalThrows = 30,
            KillerEmptyTurns = 5,
            KillerEliminations = 6,
            KillerTimesEliminated = 4,
            DuoGamesPlayed = 4,
            DuoWins = 1,
        });

        // 1000 points marqués en 50 fléchettes lancées, et la même moyenne x3.
        Assert.Equal(20.0, Number(entry, "x01PPD"), 0.001);
        Assert.Equal(60.0, Number(entry, "x01PPR"), 0.001);
        // 5 ratés sur 50 lancers.
        Assert.Equal(10.0, Number(entry, "x01ZeroRatio"), 0.001);
        // 30 fléchettes = 10 volées, dont 2 stériles.
        Assert.Equal(20.0, Number(entry, "cricketEmptyTurnRatio"), 0.001);
        // 30 fléchettes = 10 volées, dont 5 stériles.
        Assert.Equal(50.0, Number(entry, "killerEmptyTurnRatio"), 0.001);
        // 6 adversaires sortis pour 4 sorties subies.
        Assert.Equal(1.5, Number(entry, "killerEliminationRatio"), 0.001);
        // 1 victoire en duo sur 4 parties.
        Assert.Equal(25.0, Number(entry, "duoWinRatio"), 0.001);
    }

    [Fact]
    public void Les_cibles_touchees_au_Cricket_sont_publiees_telles_que_comptees_pas_rededuites()
    {
        // Le compte vient de la base : la page web ne doit surtout pas le
        // redéduire des volées à vide, c'est précisément le calcul qui était faux.
        var entry = Single(Stats("Adrien") with { CricketTotalHits = 30, CricketEmptyTurns = 2, CricketUsefulHits = 21 });

        Assert.Equal(21L, entry["cricketUsefulHits"]);
    }

    [Fact]
    public void Les_victoires_par_mode_sont_publiees_telles_quelles_pour_l_onglet_par_mode()
    {
        var entry = Single(Stats("Adrien") with { X01Wins = 5, CricketWins = 2, KillerWins = 1, DuoWins = 3, DuoGamesPlayed = 6 });

        Assert.Equal(5L, entry["x01Wins"]);
        Assert.Equal(2L, entry["cricketWins"]);
        Assert.Equal(1L, entry["killerWins"]);
        Assert.Equal(3L, entry["duoWins"]);
        Assert.Equal(6L, entry["duoGamesPlayed"]);
    }

    [Fact]
    public void Les_couleurs_sont_converties_au_format_CSS_attendu_par_la_page()
    {
        var entry = Single(Stats("Adrien", colorHex: "#FF7E57C2"));

        // Le format Android AARRGGBB est illisible par un navigateur.
        Assert.Equal("#7E57C2", entry["avatarColorHex"]);
    }

    [Fact]
    public void Les_valeurs_derivees_sont_calculees_pas_laissees_a_la_page()
    {
        var entry = Single(Stats("Adrien"));

        Assert.Equal(4L, entry["podiumFinishes"]); // 2 + 1 + 1
        Assert.Equal(9L, entry["podiumPoints"]);   // 2*3 + 1*2 + 1
        Assert.Equal(50.0, Number(entry, "winRatio"), 0.001);
    }

    [Fact]
    public void Les_joueurs_qui_n_ont_jamais_joue_sont_ecartes_du_classement_publie()
    {
        var published = LeaderboardPayload.Players(
        [
            Stats("Adrien"),
            Stats("Fiche jamais utilisee", gamesPlayed: 0, totalWins: 0, firstPlaces: 0, secondPlaces: 0, thirdPlaces: 0),
        ]);

        Assert.Equal(["Adrien"], published.Select(it => it["name"]));
    }

    [Fact]
    public void L_ordre_venant_de_la_base_est_preserve()
    {
        var published = LeaderboardPayload.Players([Stats("Laura"), Stats("Adrien"), Stats("Pere")]);

        // Le classement est déjà trié par la requête SQL : la publication ne doit
        // surtout pas le retrier autrement, la page affiche dans l'ordre reçu.
        Assert.Equal(["Laura", "Adrien", "Pere"], published.Select(it => it["name"]));
    }

    [Fact]
    public void Un_classement_vide_publie_une_liste_vide_plutot_que_d_echouer()
    {
        Assert.Empty(LeaderboardPayload.Players([]));
    }

    // ------------------------------------------------- Ajouts (non couverts avant)

    [Fact]
    public void Les_cles_sortent_dans_l_ordre_ou_l_ancienne_app_les_ecrivait()
    {
        var entry = Single(Stats("Adrien"));

        Assert.Equal(PublishedKeys, entry.Keys);
    }

    /// <summary>
    /// Le convertisseur vers Firestore ne connaît que ces types : un <c>int</c> ou un
    /// <c>float</c> qui se glisserait ici ne serait pas publié.
    /// </summary>
    [Fact]
    public void Les_valeurs_ne_sont_que_des_types_que_Firestore_sait_ecrire()
    {
        var entry = Single(
            Stats("Adrien"),
            numberHits: [new PlayerNumberHits(PlayerId: 1, BaseValue: 20, Hits: 6)]);

        string[] strings = ["name", "avatarColorHex"];
        string[] doubles =
        [
            "winRatio", "duoWinRatio", "x01PPD", "x01PPR", "x01ZeroRatio", "cricketEmptyTurnRatio",
            "killerEmptyTurnRatio", "killerEliminationRatio", "favoriteNumberRatio", "cricketAccuracy", "killerAccuracy",
        ];

        foreach (var (key, value) in entry)
        {
            if (strings.Contains(key))
            {
                Assert.IsType<string>(value);
            }
            else if (doubles.Contains(key))
            {
                Assert.IsType<double>(value);
            }
            else if (key == "topNumbers")
            {
                var list = Assert.IsAssignableFrom<IReadOnlyList<object?>>(value);
                var number = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(Assert.Single(list));
                Assert.All(number.Values, it => Assert.IsType<long>(it));
            }
            else
            {
                Assert.True(value is long, $"{key} devrait être un long, pas {value?.GetType().Name}");
            }
        }
    }

    /// <summary>
    /// Les moyennes sont calculées en <c>float</c> puis élargies en <c>double</c>, comme le
    /// faisait le SDK Firestore d'Android : la page web reçoit les mêmes chiffres
    /// qu'avant, à la dernière décimale près.
    /// </summary>
    [Fact]
    public void Les_moyennes_gardent_la_precision_float_de_l_ancienne_app()
    {
        var entry = Single(Stats("Adrien", gamesPlayed: 3, totalWins: 1) with
        {
            X01ScoredPoints = 80,
            X01TotalThrows = 3,
        });

        Assert.Equal((double)(1f / 3f * 100f), entry["winRatio"]);
        Assert.Equal((double)(80f / 3f), entry["x01PPD"]);
        Assert.Equal((double)(80f / 3f * 3f), entry["x01PPR"]);
        Assert.NotEqual(100.0 / 3.0, entry["winRatio"]);
    }

    [Fact]
    public void Le_palmares_publie_s_arrete_a_six_chiffres()
    {
        var hits = Enumerable.Range(1, 20).Select(it => new PlayerNumberHits(1, it, it)).ToList();

        var entry = Single(Stats("Adrien"), hits);

        var topNumbers = Assert.IsAssignableFrom<IReadOnlyList<object?>>(entry["topNumbers"]);
        Assert.Equal(
            [20L, 19L, 18L, 17L, 16L, 15L],
            topNumbers.Select(it => ((IReadOnlyDictionary<string, object?>)it!)["value"]));
    }

    [Fact]
    public void Sans_decompte_de_chiffres_le_palmares_est_une_liste_vide()
    {
        var entry = Single(Stats("Adrien"));

        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<object?>>(entry["topNumbers"]));
    }

    /// <summary>
    /// Chaque champ que <c>leaderboard/app.js</c> lit sur un joueur (relevé dans la page
    /// telle qu'elle est déployée) doit exister dans ce qui est publié.
    /// </summary>
    [Fact]
    public void Tous_les_champs_lus_par_app_js_existent()
    {
        string[] readByWebPage =
        [
            "name", "avatarColorHex", "gamesPlayed", "totalWins", "winRatio",
            "firstPlaces", "secondPlaces", "thirdPlaces", "podiumFinishes", "podiumPoints",
            "x01Wins", "cricketWins", "killerWins", "duoWins", "duoGamesPlayed", "duoWinRatio", "duoPartners",
            "x01TotalThrows", "x01PPD", "x01PPR", "bestDartScore", "bestTurnScore",
            "x01TripleCount", "x01DoubleCount", "x01ZeroThrows", "x01ZeroRatio", "x01EmptyTurns", "x01Busts",
            "cricketTotalHits", "cricketTriples", "cricketDoubles", "cricketEmptyTurns", "cricketUsefulHits",
            "cricketEmptyTurnRatio",
            "killerTotalThrows", "killerEmptyTurns", "killerEmptyTurnRatio",
            "killerEliminations", "killerTimesEliminated", "killerEliminationRatio",
        ];

        var entry = Single(Stats("Adrien"));

        Assert.All(readByWebPage, key => Assert.True(entry.ContainsKey(key), $"{key} manque"));
    }
}
