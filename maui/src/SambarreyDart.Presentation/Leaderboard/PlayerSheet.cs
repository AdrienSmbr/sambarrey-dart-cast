using SambarreyDart.Data.Stats;
using SambarreyDart.Domain.Training;
using SambarreyDart.Presentation.Common;

namespace SambarreyDart.Presentation.Leaderboard;

/// <summary>Les trois volets de la fiche d'un joueur.</summary>
public enum PlayerSheetTab
{
    Podium,
    ByMode,
    Numbers,
}

/// <summary>Une ligne de la fiche. <paramref name="StartsGroup"/> trace un filet au-dessus.</summary>
public sealed record SheetLine(string Label, string Value, bool IsHighlighted = false, bool StartsGroup = false);

/// <summary>Un chiffre du palmarès ; la barre se mesure au premier du classement, pas au total.</summary>
public sealed record NumberBar(string Label, int Hits, int Percent);

public sealed record SheetCard(string Title, IReadOnlyList<SheetLine> Lines)
{
    public IReadOnlyList<NumberBar> Bars { get; init; } = [];

    /// <summary>Remplace le contenu quand il n'y a rien à montrer.</summary>
    public string? EmptyText { get; init; }
}

/// <summary>Fiche d'un joueur, mise en forme une fois pour toutes : l'écran n'a plus qu'à l'afficher.</summary>
public sealed record PlayerSheet
{
    private const string NoValue = "Aucune";

    public required long PlayerId { get; init; }
    public required string Name { get; init; }
    public required string ColorHex { get; init; }
    public required string Games { get; init; }
    public required string Wins { get; init; }
    public required string Ratio { get; init; }
    public required IReadOnlyList<SheetCard> Podium { get; init; }
    public required IReadOnlyList<SheetCard> ByMode { get; init; }
    public required IReadOnlyList<SheetCard> Numbers { get; init; }

    public IReadOnlyList<SheetCard> CardsOf(PlayerSheetTab tab) => tab switch
    {
        PlayerSheetTab.Podium => Podium,
        PlayerSheetTab.ByMode => ByMode,
        _ => Numbers,
    };

    public static PlayerSheet Build(PlayerStatAggregate stat, IReadOnlyList<PlayerNumberHits> topNumbers) => new()
    {
        PlayerId = stat.PlayerId,
        Name = stat.Name,
        ColorHex = stat.AvatarColorHex,
        Games = $"{stat.GamesPlayed}",
        Wins = $"{stat.TotalWins}",
        Ratio = Percent(stat.WinRatio, 0),
        Podium = PodiumCards(stat),
        ByMode = ModeCards(stat),
        Numbers = NumberCards(stat, topNumbers),
    };

    /// <summary>Pourcentage en français : « 48,5% ».</summary>
    internal static string Percent(float value, int decimals) => $"{FrenchNumber.Format(value, decimals)}%";

    private static IReadOnlyList<SheetCard> PodiumCards(PlayerStatAggregate stat) =>
    [
        new("Podium",
        [
            new("Premières places", $"{stat.FirstPlaces}"),
            new("Deuxièmes places", $"{stat.SecondPlaces}"),
            new("Troisièmes places", $"{stat.ThirdPlaces}"),
            new("Montées sur le podium", $"{stat.PodiumFinishes}", StartsGroup: true),
            new("Points podium", $"{stat.PodiumPoints}", IsHighlighted: true),
        ]),
        new("Duo",
        [
            new("Parties en duo", $"{stat.DuoGamesPlayed}"),
            new("Victoires en duo", $"{stat.DuoWins}"),
            new("Taux de victoire", Percent(stat.DuoWinRatio, 0), IsHighlighted: true),
            new("Coéquipiers différents", $"{stat.DuoPartners}", StartsGroup: true),
        ]),
    ];

    private static IReadOnlyList<SheetCard> ModeCards(PlayerStatAggregate stat) =>
    [
        new("301 / 501 (X01)",
        [
            new("Victoires", $"{stat.X01Wins}"),
            new("Lancers Total", $"{stat.X01TotalThrows}", StartsGroup: true),
            new("Moy. / Fléchette (PPD)", $"{FrenchNumber.Format(stat.X01PPD, 1)} pts"),
            new("Moy. / Volée (PPR)", $"{FrenchNumber.Format(stat.X01PPR, 1)} pts", IsHighlighted: true),
            new("Meilleure fléchette", $"{stat.BestDartScore} pts"),
            new("Meilleure volée", $"{stat.BestTurnScore} pts"),
            new("Triples", $"{stat.X01TripleCount}", StartsGroup: true),
            new("Doubles", $"{stat.X01DoubleCount}"),
            new("Ratés (0)", $"{stat.X01ZeroThrows}"),
            new("Taux de Raté", Percent(stat.X01ZeroRatio, 1)),
            new("Tours à vide", $"{stat.X01EmptyTurns}"),
            new("Volées perdues (buste)", $"{stat.X01Busts}"),
        ]),
        new("Cricket",
        [
            new("Victoires", $"{stat.CricketWins}"),
            new("Lancers Total", $"{stat.CricketTotalHits}", StartsGroup: true),
            new("Triples", $"{stat.CricketTriples}"),
            new("Doubles", $"{stat.CricketDoubles}"),
            new("Tours à vide", $"{stat.CricketEmptyTurns}", IsHighlighted: true, StartsGroup: true),
            new("Cibles touchées", $"{stat.CricketUsefulHits}"),
            new("Taux de tour à vide", Percent(stat.CricketEmptyTurnRatio, 1)),
        ]),
        new("Killer",
        [
            new("Victoires", $"{stat.KillerWins}"),
            new("Adversaires éliminés", $"{stat.KillerEliminations}", IsHighlighted: true, StartsGroup: true),
            new("Fois éliminé", $"{stat.KillerTimesEliminated}"),
            new("Ratio élim. / subies", FrenchNumber.Format(stat.KillerEliminationRatio, 2)),
            new("Lancers Total", $"{stat.KillerTotalThrows}", StartsGroup: true),
            new("Tours à vide", $"{stat.KillerEmptyTurns}"),
            new("Taux de tour à vide", Percent(stat.KillerEmptyTurnRatio, 1)),
        ]),
    ];

    private static IReadOnlyList<SheetCard> NumberCards(PlayerStatAggregate stat, IReadOnlyList<PlayerNumberHits> topNumbers)
    {
        SheetCard favorites;
        if (topNumbers.Count == 0)
        {
            favorites = new SheetCard("Chiffres favoris", []) { EmptyText = "Aucune fléchette enregistrée." };
        }
        else
        {
            var best = Math.Max(1, topNumbers[0].Hits);
            favorites = new SheetCard("Chiffres favoris",
            [
                new("Fléchettes lancées", $"{stat.TotalDarts}", StartsGroup: true),
                new("Part du chiffre préféré", Percent(stat.FavoriteNumberRatio, 1), IsHighlighted: true),
            ])
            {
                Bars = topNumbers
                    .Select(number => new NumberBar(NumberLabel(number.BaseValue), number.Hits, number.Hits * 100 / best))
                    .ToList(),
            };
        }

        return
        [
            favorites,
            new("Records",
            [
                new("Meilleure volée", $"{stat.BestTurnScore} pts"),
                new("Meilleure fléchette", $"{stat.BestDartScore} pts"),
                new("Meilleur checkout", $"{stat.X01BestCheckout} pts", IsHighlighted: true),
                new("Victoire la plus rapide", stat.X01FastestWinDarts > 0 ? $"{stat.X01FastestWinDarts} fléchettes" : NoValue),
                new("Volées à 180", $"{stat.X01Turns180}", StartsGroup: true),
                new("Volées à 140+", $"{stat.X01Turns140Plus}"),
                new("Volées à 100+", $"{stat.X01Turns100Plus}"),
                new("Triples 20", $"{stat.X01TripleTwenty}"),
                new("Victoires d'affilée", $"{stat.CurrentWinStreak}", StartsGroup: true),
            ]),
            new("Précision",
            [
                new("Bulls (25)", $"{stat.BullHits}"),
                new("Dont au centre (50)", $"{stat.DoubleBullHits}"),
                new("Cible fétiche au Cricket", stat.CricketFavoriteTarget > 0
                    ? $"{NumberLabel(stat.CricketFavoriteTarget)} ({stat.CricketFavoriteTargetHits}×)"
                    : NoValue, StartsGroup: true),
                new("Cibles touchées / lancers", Percent(stat.CricketAccuracy, 1)),
                new("Killer : son chiffre", $"{stat.KillerOwnHits}", StartsGroup: true),
                new("Killer : chiffre adverse", $"{stat.KillerHitsOnOpponents}"),
                new("Fléchettes utiles au Killer", Percent(stat.KillerAccuracy, 1), IsHighlighted: true),
            ]),
        ];
    }

    /// <summary>Le 25 s'appelle le bull : écrit en chiffre, on chercherait un secteur qui n'existe pas.</summary>
    private static string NumberLabel(int value) => value == 25 ? "BULL" : $"{value}";
}
