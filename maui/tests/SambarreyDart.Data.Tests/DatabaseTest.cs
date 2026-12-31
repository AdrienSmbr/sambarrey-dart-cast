using SambarreyDart.Data.Dao;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests;

/// <summary>
/// Base des tests qui passent par une vraie base.
///
/// La base vit en mémoire et est recréée à chaque test : aucun état ne fuit d'un test à l'autre, et
/// rien ne traîne sur le disque. Les requêtes tournent pour de vrai, sur le même SQLite que l'app.
/// </summary>
public abstract class DatabaseTest : IDisposable
{
    protected DatabaseTest()
    {
        Db = DartDatabase.OpenInMemory();
        Repository = new DartRepository(Db);
    }

    protected DartDatabase Db { get; }

    protected DartRepository Repository { get; }

    public virtual void Dispose()
    {
        Db.Dispose();
        GC.SuppressFinalize(this);
    }

    // ------------------------------------------------------------- RACCOURCIS

    protected Task<long> AddPlayer(string name, string color = "#FFFF6D00") => AddPlayer(Db, name, color);

    protected static Task<long> AddPlayer(DartDatabase database, string name, string color = "#FFFF6D00") =>
        Task.FromResult(new PlayerDao(database).InsertPlayer(new PlayerEntity { Name = name, AvatarColorHex = color }));

    /// <summary>Joue une volée complète pour un joueur.</summary>
    /// <param name="darts">Couples (valeur de base, multiplicateur).</param>
    protected Task PlayTurn(
        long matchId, long playerId, int turnIndex, IReadOnlyList<(int BaseValue, int Multiplier)> darts, bool isBust = false) =>
        PlayTurn(Repository, matchId, playerId, turnIndex, darts, isBust);

    protected static async Task PlayTurn(
        DartRepository repository,
        long matchId,
        long playerId,
        int turnIndex,
        IReadOnlyList<(int BaseValue, int Multiplier)> darts,
        bool isBust = false)
    {
        for (var index = 0; index < darts.Count; index++)
        {
            await repository.RegisterThrowAsync(
                matchId: matchId,
                playerId: playerId,
                turnIndex: turnIndex,
                dartIndex: index + 1,
                baseValue: darts[index].BaseValue,
                multiplier: darts[index].Multiplier,
                // Comme en vrai : seule la fléchette qui fait dépasser porte le drapeau, les
                // précédentes de la volée restent « normales » en base.
                isBust: isBust && index == darts.Count - 1);
        }
    }

    /// <summary>Partie complète prête à l'emploi : créée, jouée nulle part, puis close.</summary>
    protected Task<long> CompletedMatch(
        GameType gameType,
        IReadOnlyList<long> playerIds,
        long winnerId,
        IReadOnlyDictionary<long, int>? finalRanks = null,
        IReadOnlyDictionary<long, int>? teamByPlayerId = null,
        IReadOnlyDictionary<long, KillerOutcome>? killerOutcomes = null) =>
        CompletedMatch(Repository, gameType, playerIds, winnerId, finalRanks, teamByPlayerId, killerOutcomes);

    protected static async Task<long> CompletedMatch(
        DartRepository repository,
        GameType gameType,
        IReadOnlyList<long> playerIds,
        long winnerId,
        IReadOnlyDictionary<long, int>? finalRanks = null,
        IReadOnlyDictionary<long, int>? teamByPlayerId = null,
        IReadOnlyDictionary<long, KillerOutcome>? killerOutcomes = null)
    {
        var matchId = await repository.CreateMatchAsync(
            gameType: gameType,
            startingScore: gameType.IsX01() ? 301 : 0,
            doubleOut: true,
            playerIds: playerIds,
            teamByPlayerId: teamByPlayerId);
        await repository.CompleteMatchAsync(
            matchId: matchId,
            winnerId: winnerId,
            finalScore: 0,
            finalRanks: finalRanks,
            killerOutcomes: killerOutcomes);
        return matchId;
    }

    /// <summary>Nombre de lignes d'une table, lu directement.</summary>
    protected static long Count(DartDatabase database, string table)
    {
        using var command = database.Connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {table}";
        return (long)command.ExecuteScalar()!;
    }
}
