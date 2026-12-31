using SambarreyDart.Data;
using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.DevHost;

/// <summary>Des joueurs fictifs et des parties jouées au hasard, toujours les mêmes d'un lancement à l'autre.</summary>
internal static class DemoData
{
    public static readonly string[] Names =
        ["Camille", "Jules", "Inès", "Hugo", "Léa", "Marius", "Zoé", "Victor", "Rose", "Oscar", "Jean-Baptiste", "Nina"];

    public static readonly string[] Colors =
        ["#FFE91E63", "#FF00B0FF", "#FFFFB300", "#FF43A047", "#FF9C27B0", "#FFFF7043", "#FF26C6DA", "#FF8D6E63",
         "#FFF06292", "#FF5C6BC0", "#FFD4E157", "#FFE53935"];

    public static async Task SeedAsync(DartRepository repository)
    {
        var random = new Random(7);
        var ids = new List<long>();
        for (var i = 0; i < Names.Length; i++) ids.Add(await repository.InsertPlayerAsync(Names[i], Colors[i]));

        GameType[] types =
        [
            GameType.X01_501, GameType.Cricket, GameType.Killer, GameType.X01_301, GameType.KillerCompetitive,
            GameType.X01Team, GameType.CricketTeam, GameType.KillerCompetitiveTeam,
        ];

        // Seize parties terminées, puis une en cours par famille de jeu.
        for (var i = 0; i < 16; i++) await PlayAsync(repository, random, types[i % types.Length], ids, int.MaxValue);
        foreach (var type in new[] { GameType.KillerCompetitiveTeam, GameType.Killer, GameType.Cricket, GameType.X01_501 })
        {
            await PlayAsync(repository, random, type, ids, 32);
        }
    }

    private static async Task PlayAsync(DartRepository repository, Random random, GameType type, List<long> pool, int maxThrows)
    {
        var players = pool.OrderBy(_ => random.Next()).Take(4).ToList();
        var startingScore = type == GameType.X01_301 ? 301 : 501;
        var teams = type.IsTeamMode()
            ? players.Select((id, index) => (id, team: index % 2 + 1)).ToDictionary(entry => entry.id, entry => entry.team)
            : new Dictionary<long, int>();
        var matchId = await repository.CreateMatchAsync(type, startingScore, false, players, teams);

        var targets = Enumerable.Range(1, 20).OrderBy(_ => random.Next()).Take(4).ToList();
        if (type.IsKiller())
        {
            for (var i = 0; i < players.Count; i++) await repository.SetKillerTargetNumberAsync(matchId, players[i], targets[i]);
        }

        var replayPlayers = players.Select((id, i) =>
            new ReplayPlayer(id, "", "", type.IsKiller() ? targets[i] : 0)).ToList();
        var config = new ReplayConfig(type, startingScore, false);
        var cutThroat = teams.Count == 0 && players.Count > 2;
        var throws = new List<ReplayThrow>();
        var state = GameReplay.Replay(config, replayPlayers, throws, cutThroat, teams);

        while (state.WinnerId is null && throws.Count < Math.Min(maxThrows, 600))
        {
            var number = type.IsKiller() ? targets[random.Next(4)]
                : type.IsCricket() ? CricketEngine.TargetNumbers[random.Next(7)]
                : random.Next(5) == 0 ? 20 : random.Next(1, 21);
            if (random.Next(6) == 0) number = 0;
            var multiplier = number is 0 or 25 || random.Next(4) != 0 ? 1 : random.Next(2, 4);

            await repository.RegisterThrowAsync(
                matchId, state.ActivePlayerId, state.TurnIndex, state.CurrentTurnDarts.Count + 1, number, multiplier, false);
            throws.Add(new ReplayThrow(state.ActivePlayerId, number, multiplier));
            state = GameReplay.Replay(config, replayPlayers, throws, cutThroat, teams);
        }

        if (state.WinnerId is not { } winner) return;
        var eliminated = state.EliminationOrder.ToHashSet();
        await repository.CompleteMatchAsync(
            matchId, winner, 0,
            FinalRanking.Compute(type, state, teams, cutThroat),
            type.IsKiller()
                ? players.ToDictionary(id => id, id => new KillerOutcome(state.EliminationsByPlayer.GetValueOrDefault(id), eliminated.Contains(id)))
                : null);
    }
}
