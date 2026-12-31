using System.Globalization;

namespace SambarreyDart.Cloud.Tests.Support;

/// <summary>
/// Jeu d'essai calqué sur la forme réelle du document <c>leaderboard/current</c> (réponse REST
/// de Firestore : mêmes 40 champs par joueur, mêmes types, doubles entiers écrits sans décimale,
/// <c>updatedAt</c> en <c>timestampValue</c>), avec des joueurs et des chiffres inventés.
/// </summary>
internal static class LeaderboardFixture
{
    /// <summary>Les champs entiers d'une fiche joueur, dans le document réel.</summary>
    public static readonly string[] IntegerFields =
    [
        "gamesPlayed", "totalWins", "firstPlaces", "secondPlaces", "thirdPlaces", "podiumFinishes", "podiumPoints",
        "x01Wins", "cricketWins", "killerWins", "duoWins", "duoGamesPlayed", "duoPartners",
        "x01TotalThrows", "bestDartScore", "bestTurnScore", "x01TripleCount", "x01DoubleCount", "x01ZeroThrows",
        "x01EmptyTurns", "x01Busts",
        "cricketTotalHits", "cricketTriples", "cricketDoubles", "cricketEmptyTurns", "cricketUsefulHits",
        "killerTotalThrows", "killerEmptyTurns", "killerEliminations", "killerTimesEliminated",
    ];

    /// <summary>Les champs décimaux (moyennes et ratios) d'une fiche joueur, dans le document réel.</summary>
    public static readonly string[] DoubleFields =
    [
        "winRatio", "duoWinRatio", "x01PPD", "x01PPR", "x01ZeroRatio",
        "cricketEmptyTurnRatio", "killerEmptyTurnRatio", "killerEliminationRatio",
    ];

    public const string UpdatedAtText = "2026-09-01T18:30:15.250Z";

    public static readonly DateTimeOffset UpdatedAt = new(2026, 9, 1, 18, 30, 15, 250, TimeSpan.Zero);

    /// <summary>Trois joueurs inventés : 12 + 9 + 1 = 22 parties.</summary>
    public const long TotalGamesPlayed = 22;

    public static string Document() => Document(
        Player("Capucine", "#4CAF50", gamesPlayed: 12, winRatio: "58.33333206176758", ppd: "13.25"),
        Player("Barnabé", "#D500F9", gamesPlayed: 9, winRatio: "33.33333206176758", ppd: "11.071428298950195"),
        // Ratios entiers : Firestore les renvoie sans décimale ("doubleValue": 100).
        Player("Zoé", "#FF6D00", gamesPlayed: 1, winRatio: "100", ppd: "0"));

    /// <summary>Un document dont les joueurs n'ont que leur nom et leur nombre de parties.</summary>
    public static string DocumentWithGames(params long[] gamesPlayed)
    {
        var players = gamesPlayed.Select((games, index) => Map(
        [
            ("name", Text($"Joueur {index + 1}")),
            ("gamesPlayed", Integer(games)),
        ]));
        return Document(players.ToArray());
    }

    public static string Document(params string[] players)
    {
        // Une liste vide revient de Firestore sans "values".
        var array = players.Length == 0 ? "{}" : $$"""{"values":[{{string.Join(",", players)}}]}""";
        return $$"""
            {
              "name": "projects/projet-test/databases/(default)/documents/leaderboard/current",
              "fields": {
                "players": { "arrayValue": {{array}} },
                "updatedAt": { "timestampValue": "{{UpdatedAtText}}" }
              },
              "createTime": "2026-08-12T06:22:20.191944Z",
              "updateTime": "2026-09-01T18:30:15.301575Z"
            }
            """;
    }

    private static string Player(string name, string color, long gamesPlayed, string winRatio, string ppd)
    {
        var fields = new List<(string Key, string Value)>
        {
            ("name", Text(name)),
            ("avatarColorHex", Text(color)),
        };
        foreach (var field in IntegerFields)
        {
            fields.Add((field, Integer(field == "gamesPlayed" ? gamesPlayed : field.Length % 7)));
        }

        foreach (var field in DoubleFields)
        {
            fields.Add((field, Decimal(field switch
            {
                "winRatio" => winRatio,
                "x01PPD" => ppd,
                _ => "0",
            })));
        }

        return Map(fields);
    }

    private static string Text(string value) => "{\"stringValue\":\"" + value + "\"}";

    private static string Integer(long value) =>
        "{\"integerValue\":\"" + value.ToString(CultureInfo.InvariantCulture) + "\"}";

    private static string Decimal(string literal) => "{\"doubleValue\":" + literal + "}";

    private static string Map(IEnumerable<(string Key, string Value)> fields) =>
        "{\"mapValue\":{\"fields\":{"
        + string.Join(",", fields.Select(field => "\"" + field.Key + "\":" + field.Value))
        + "}}}";
}
