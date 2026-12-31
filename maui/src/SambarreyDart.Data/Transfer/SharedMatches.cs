using Microsoft.Data.Sqlite;
using SambarreyDart.Data.Dao;
using SambarreyDart.Domain.Entities;
using static SambarreyDart.Data.SqliteExtensions;

namespace SambarreyDart.Data.Transfer;

/// <summary>
/// Les parties que deux bases ont en commun, et ce qu'elles apprennent des joueurs.
///
/// Une partie se reconnaît à sa date de création (à la milliseconde), son mode et son score de départ.
/// Ses joueurs ne suffisent pas : une fiche a pu être supprimée ou renommée d'un côté entre-temps. Ils
/// servent, avec les lancers, à ne pas confondre deux parties créées au même instant.
/// </summary>
internal sealed class SharedMatches
{
    private readonly SqliteConnection _source;
    private readonly SqliteConnection _target;

    private SharedMatches(SqliteConnection source, SqliteConnection target)
    {
        _source = source;
        _target = target;
    }

    /// <summary>Identifiant côté source vers identifiant côté cible.</summary>
    public Dictionary<long, long> Matches { get; } = [];

    /// <summary>
    /// Les joueurs reconnus parce qu'ils tiennent la même place dans les mêmes parties, même sous un
    /// autre nom : identifiant côté source vers identifiant côté cible.
    /// </summary>
    public Dictionary<long, long> Players { get; private set; } = [];

    public static SharedMatches Find(SqliteConnection source, SqliteConnection target)
    {
        var shared = new SharedMatches(source, target);
        shared.Link();
        return shared;
    }

    private void Link()
    {
        var available = ReadGames(_target).GroupBy(game => game.Key).ToDictionary(group => group.Key, group => group.ToList());
        var votes = new Dictionary<(long Source, long Target), int>();
        // D'abord les parties aux mêmes joueurs : à date égale, elles passent avant les ressemblances.
        var remaining = new List<Game>();
        foreach (var game in ReadGames(_source))
        {
            if (!available.TryGetValue(game.Key, out var candidates)) continue;
            if (candidates.Find(game.HasSamePlayers) is { } same) Accept(game, same, candidates, votes);
            else remaining.Add(game);
        }

        foreach (var game in remaining)
        {
            var candidates = available[game.Key];
            if (candidates.Find(candidate => IsSame(game, candidate)) is { } same) Accept(game, same, candidates, votes);
        }

        Players = Elect(votes);
    }

    private void Accept(Game source, Game target, List<Game> candidates, Dictionary<(long, long), int> votes)
    {
        Matches[source.Id] = target.Id;
        candidates.Remove(target);
        foreach (var pair in PairPlayers(source, target))
        {
            votes[pair] = votes.GetValueOrDefault(pair) + 1;
        }
    }

    /// <summary>Joueurs différents : les lancers tranchent ; sans eux (effacés d'un côté), un nom commun suffit.</summary>
    private bool IsSame(Game source, Game target)
    {
        var sourceDarts = Darts(_source, source.Id);
        var targetDarts = Darts(_target, target.Id);
        if (sourceDarts.Count > 0 && targetDarts.Count > 0) return sourceDarts.Overlaps(targetDarts);
        return source.Seats.Count == 0 || target.Seats.Count == 0
               || source.Seats.Any(seat => target.Seats.Any(other => other.Name == seat.Name));
    }

    /// <summary>
    /// Qui est qui dans une même partie : même nom et même place, puis même nom, puis même place si les
    /// lancers ne disent pas le contraire (fiche renommée).
    /// </summary>
    private IEnumerable<(long Source, long Target)> PairPlayers(Game source, Game target)
    {
        var left = source.Seats.ToList();
        var right = target.Seats.ToList();
        var pairs = new List<(long, long)>();

        void Pair(Func<Seat, Seat, bool> matches)
        {
            foreach (var seat in left.ToList())
            {
                if (right.Find(other => matches(seat, other)) is not { } found) continue;
                pairs.Add((seat.PlayerId, found.PlayerId));
                left.Remove(seat);
                right.Remove(found);
            }
        }

        Pair((a, b) => a.Name == b.Name && a.Position == b.Position);
        Pair((a, b) => a.Name == b.Name);
        Pair((a, b) => a.Position == b.Position && HasCompatibleDarts(source.Id, a.PlayerId, target.Id, b.PlayerId));
        return pairs;
    }

    private bool HasCompatibleDarts(long sourceMatch, long sourcePlayer, long targetMatch, long targetPlayer)
    {
        var mine = Darts(_source, sourceMatch, sourcePlayer);
        var theirs = Darts(_target, targetMatch, targetPlayer);
        return mine.Count == 0 || theirs.Count == 0 || mine.Overlaps(theirs);
    }

    /// <summary>Un joueur d'un côté pour un joueur de l'autre : le couple vu dans le plus de parties l'emporte.</summary>
    private static Dictionary<long, long> Elect(Dictionary<(long Source, long Target), int> votes)
    {
        var elected = new Dictionary<long, long>();
        var taken = new HashSet<long>();
        foreach (var ((source, target), _) in votes
                     .OrderByDescending(vote => vote.Value).ThenBy(vote => vote.Key.Source).ThenBy(vote => vote.Key.Target))
        {
            if (!elected.ContainsKey(source) && taken.Add(target)) elected[source] = target;
        }
        return elected;
    }

    private static List<Game> ReadGames(SqliteConnection connection)
    {
        var names = connection.Query("SELECT * FROM players", EntityMappers.Player)
            .ToDictionary(player => player.Id, player => PlayerNames.Normalize(player.Name));
        var seats = connection.Query("SELECT * FROM match_players", EntityMappers.MatchPlayer)
            .Where(seat => names.ContainsKey(seat.PlayerId))
            .ToLookup(seat => seat.MatchId, seat => new Seat(seat.PlayerId, names[seat.PlayerId], seat.OrderPosition));
        return connection.Query("SELECT * FROM matches ORDER BY id ASC", EntityMappers.Match)
            .Select(match => new Game(
                match.Id, (match.CreatedAt, match.GameType, match.StartingScore), seats[match.Id].OrderBy(seat => seat.Position).ToList()))
            .ToList();
    }

    private static HashSet<Dart> Darts(SqliteConnection connection, long matchId, long? playerId = null) =>
        connection.Query("SELECT * FROM throws WHERE matchId = :matchId", EntityMappers.Throw, P(":matchId", matchId))
            .Where(dart => playerId is null || dart.PlayerId == playerId)
            .Select(dart => new Dart(dart.Timestamp, dart.TurnIndex, dart.DartIndex, dart.BaseValue, dart.Multiplier))
            .ToHashSet();

    private sealed record Seat(long PlayerId, string Name, int Position);

    private sealed record Game(long Id, (long CreatedAt, GameType Type, int StartingScore) Key, List<Seat> Seats)
    {
        public bool HasSamePlayers(Game other) =>
            Seats.Select(seat => seat.Name).Order(StringComparer.Ordinal)
                .SequenceEqual(other.Seats.Select(seat => seat.Name).Order(StringComparer.Ordinal));
    }

    private readonly record struct Dart(long Timestamp, int Turn, int Index, int BaseValue, int Multiplier);
}
