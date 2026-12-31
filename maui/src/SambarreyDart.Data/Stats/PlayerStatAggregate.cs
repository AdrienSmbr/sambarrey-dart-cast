namespace SambarreyDart.Data.Stats;

/// <summary>
/// Le bilan complet d'un joueur, tel qu'il sort de la requête du classement
/// (<see cref="StatDao.GetLeaderboardStats"/>).
///
/// Les compteurs viennent de la base ; les moyennes et ratios sont calculés ici,
/// en <c>float</c> comme dans l'ancienne app, pour que l'écran, la télé et la
/// page web affichent exactement les mêmes valeurs.
/// </summary>
public sealed record PlayerStatAggregate
{
    public long PlayerId { get; init; }
    public string Name { get; init; } = "";
    public string AvatarColorHex { get; init; } = "";

    // GÉNÉRAL
    public int GamesPlayed { get; init; }

    /// <summary>Fléchettes lancées, tous modes confondus.</summary>
    public int TotalDarts { get; init; }

    /// <summary>Victoires d'affilée depuis la dernière défaite.</summary>
    public int CurrentWinStreak { get; init; }

    /// <summary>Le chiffre le plus souvent touché, tous modes confondus (0 = jamais lancé).</summary>
    public int FavoriteNumber { get; init; }

    public int FavoriteNumberHits { get; init; }

    /// <summary>Fléchettes dans le bull (25), dont celles au centre (50).</summary>
    public int BullHits { get; init; }

    public int DoubleBullHits { get; init; }
    public int TotalWins { get; init; }
    public int X01Wins { get; init; }
    public int CricketWins { get; init; }
    public int KillerWins { get; init; }

    // X01 STATS

    /// <summary>Points réellement marqués : une volée bustée n'en rapporte aucun.</summary>
    public int X01ScoredPoints { get; init; }

    /// <summary>Meilleure fléchette seule (60 au maximum, hors double bull).</summary>
    public int BestDartScore { get; init; }

    /// <summary>Meilleur total sur une volée de 3, bustes exclus (180 au maximum).</summary>
    public int BestTurnScore { get; init; }

    public int X01TotalThrows { get; init; }

    /// <summary>Lancers à 0 (ratés).</summary>
    public int X01ZeroThrows { get; init; }

    /// <summary>Nombre de triples (T20, T19, etc.).</summary>
    public int X01TripleCount { get; init; }

    /// <summary>Nombre de doubles.</summary>
    public int X01DoubleCount { get; init; }

    /// <summary>Volées de 3 fléchettes à 0 point.</summary>
    public int X01EmptyTurns { get; init; }

    /// <summary>Volées perdues pour dépassement.</summary>
    public int X01Busts { get; init; }

    /// <summary>Volées à 100 points ou plus, bustes exclus.</summary>
    public int X01Turns100Plus { get; init; }

    /// <summary>Volées à 140 points ou plus, bustes exclus.</summary>
    public int X01Turns140Plus { get; init; }

    /// <summary>Le maximum : trois triples 20 dans la même volée.</summary>
    public int X01Turns180 { get; init; }

    /// <summary>Triples 20, la fléchette de référence au X01.</summary>
    public int X01TripleTwenty { get; init; }

    /// <summary>Points de la volée qui a fini une partie gagnée : le meilleur checkout.</summary>
    public int X01BestCheckout { get; init; }

    /// <summary>Le moins de fléchettes ayant suffi à gagner une partie (0 = aucune victoire).</summary>
    public int X01FastestWinDarts { get; init; }

    // CRICKET STATS
    public int CricketTotalHits { get; init; }
    public int CricketTriples { get; init; }
    public int CricketDoubles { get; init; }

    /// <summary>Volées de 3 fléchettes n'ayant touché aucune cible du Cricket.</summary>
    public int CricketEmptyTurns { get; init; }

    /// <summary>Fléchettes ayant réellement touché une cible (15-20 ou bull).</summary>
    public int CricketUsefulHits { get; init; }

    /// <summary>La cible du Cricket la plus souvent touchée (0 = aucune).</summary>
    public int CricketFavoriteTarget { get; init; }

    public int CricketFavoriteTargetHits { get; init; }

    // KILLER STATS
    public int KillerTotalThrows { get; init; }

    /// <summary>Volées de 3 fléchettes n'ayant touché le chiffre d'aucun joueur.</summary>
    public int KillerEmptyTurns { get; init; }

    /// <summary>Adversaires sortis, toutes parties confondues.</summary>
    public int KillerEliminations { get; init; }

    /// <summary>Parties de Killer où le joueur s'est fait sortir.</summary>
    public int KillerTimesEliminated { get; init; }

    /// <summary>Fléchettes sur son propre chiffre : au compétitif, ce sont les soins.</summary>
    public int KillerOwnHits { get; init; }

    /// <summary>Fléchettes sur le chiffre d'un autre joueur en lice.</summary>
    public int KillerHitsOnOpponents { get; init; }

    // PODIUM
    public int FirstPlaces { get; init; }
    public int SecondPlaces { get; init; }
    public int ThirdPlaces { get; init; }

    // DUO
    public int DuoGamesPlayed { get; init; }
    public int DuoWins { get; init; }

    /// <summary>Nombre de coéquipiers différents avec qui le joueur a fait équipe.</summary>
    public int DuoPartners { get; init; }

    public float WinRatio =>
        GamesPlayed > 0 ? ((float)TotalWins / (float)GamesPlayed) * 100f : 0f;

    /// <summary>
    /// Points par fléchette : ce qu'on a marqué divisé par ce qu'on a lancé.
    ///
    /// Les deux termes portent sur le même ensemble de fléchettes : une volée
    /// bustée compte au dénominateur et rapporte zéro au numérateur. Diviser les
    /// points des seules volées valides par le nombre total de fléchettes, ou
    /// l'inverse, donnait deux moyennes différentes selon l'écran.
    /// </summary>
    public float X01PPD =>
        X01TotalThrows > 0 ? (float)X01ScoredPoints / (float)X01TotalThrows : 0f;

    /// <summary>Points par volée de 3, la lecture habituelle aux fléchettes.</summary>
    public float X01PPR => X01PPD * 3f;

    public float X01ZeroRatio =>
        X01TotalThrows > 0 ? ((float)X01ZeroThrows / (float)X01TotalThrows) * 100f : 0f;

    /// <summary>Total des volées stériles, tous modes confondus.</summary>
    public int TotalEmptyTurns => X01EmptyTurns + CricketEmptyTurns + KillerEmptyTurns;

    /// <summary>
    /// Éliminations rapportées aux fois où on s'est fait sortir.
    ///
    /// Au-dessus de 1, on sort plus de monde qu'on ne se fait sortir. Sans
    /// élimination subie, le ratio vaut le nombre d'éliminations : c'est la
    /// lecture la plus parlante d'un sans-faute, plutôt qu'un infini.
    /// </summary>
    public float KillerEliminationRatio =>
        KillerTimesEliminated > 0
            ? (float)KillerEliminations / (float)KillerTimesEliminated
            : (float)KillerEliminations;

    private int CricketTurns => CricketTotalHits / 3;
    private int KillerTurns => KillerTotalThrows / 3;

    public float CricketEmptyTurnRatio =>
        CricketTurns > 0 ? CricketEmptyTurns * 100f / CricketTurns : 0f;

    public float KillerEmptyTurnRatio =>
        KillerTurns > 0 ? KillerEmptyTurns * 100f / KillerTurns : 0f;

    /// <summary>Nombre de fois où le joueur est monté sur le podium.</summary>
    public int PodiumFinishes => FirstPlaces + SecondPlaces + ThirdPlaces;

    /// <summary>
    /// Score de podium : 3 points pour une victoire, 2 pour une 2e place, 1 pour
    /// une 3e. Sert à départager le classement général : gagner reste ce qui
    /// compte, mais monter souvent sur le podium n'est plus invisible.
    /// </summary>
    public int PodiumPoints => FirstPlaces * 3 + SecondPlaces * 2 + ThirdPlaces;

    public float DuoWinRatio =>
        DuoGamesPlayed > 0 ? DuoWins * 100f / DuoGamesPlayed : 0f;

    /// <summary>Part des fléchettes parties sur le chiffre préféré.</summary>
    public float FavoriteNumberRatio =>
        TotalDarts > 0 ? FavoriteNumberHits * 100f / TotalDarts : 0f;

    /// <summary>
    /// Fléchettes ayant touché un chiffre en jeu au Killer, le sien ou celui
    /// d'un autre : tout le reste part dans le décor et ne change rien.
    /// </summary>
    public int KillerUsefulThrows => KillerOwnHits + KillerHitsOnOpponents;

    public float KillerAccuracy =>
        KillerTotalThrows > 0 ? KillerUsefulThrows * 100f / KillerTotalThrows : 0f;

    public float CricketAccuracy =>
        CricketTotalHits > 0 ? CricketUsefulHits * 100f / CricketTotalHits : 0f;
}
