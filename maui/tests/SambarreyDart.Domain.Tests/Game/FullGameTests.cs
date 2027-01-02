using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

/// <summary>
/// Parties complètes rejouées de bout en bout, de la première fléchette au classement final.
///
/// Les tests unitaires vérifient chaque règle isolément ; ceux-ci vérifient qu'elles
/// s'enchaînent correctement sur une vraie partie, y compris quand on annule des lancers.
/// </summary>
public class FullGameTests
{
    private static ReplayThrow D(int baseValue, int multiplier = 1) => new(0, baseValue, multiplier);

    // ------------------------------------------------------- 301 double out

    [Fact]
    public void Une_partie_de_301_double_out_se_rejoue_jusqu_a_la_victoire()
    {
        ReplayPlayer[] players = [new(1, "Alice", "#FF0000"), new(2, "Bob", "#00FF00")];
        var config = new ReplayConfig(GameType.X01_301, 301, DoubleOut: true);
        ReplayThrow[] throws =
        [
            // Tour 1
            D(20, 3), D(20, 3), D(20, 3),   // Alice : 180, reste 121
            D(20, 3), D(19, 3), D(18, 3),   // Bob : 171, reste 130
            // Tour 2
            D(20, 3), D(20, 3),             // Alice : 61 puis 1 : bust, retour à 121
            D(20, 3), D(20), D(18),         // Bob : 98, reste 32
            // Tour 3
            D(19, 3), D(16), D(8, 2),       // Alice : 89, reste 32
            D(16), D(8), D(4, 2),           // Bob : 16, 8 puis double 4 : gagné
        ];

        // Après le bust d'Alice (8 fléchettes) : son score revient à 121 et la main passe.
        var afterBust = GameReplay.Replay(config, players, throws[..8]);
        Assert.Equal(121, afterBust.X01Players[0].RemainingScore);
        Assert.Equal(121, afterBust.X01Players[0].ScoreAtTurnStart);
        Assert.Equal("Bust : impossible de laisser 1 en Double Out", afterBust.BustMessage);
        Assert.Equal(2L, afterBust.ActivePlayerId);
        Assert.Empty(afterBust.CurrentTurnDarts);
        Assert.Equal(2, afterBust.TurnIndex);
        Assert.Null(afterBust.WinnerId);

        // Juste avant la dernière fléchette : Bob est à 8, la sortie proposée est D4.
        var beforeLastDart = GameReplay.Replay(config, players, throws[..^1]);
        Assert.Null(beforeLastDart.WinnerId);
        Assert.Equal(8, beforeLastDart.X01Players[1].RemainingScore);
        Assert.Equal(32, beforeLastDart.X01Players[1].ScoreAtTurnStart);
        Assert.Equal(["16", "8"], beforeLastDart.CurrentTurnDarts.Select(d => d.Text));
        Assert.Equal("D4", CheckoutHelper.GetCheckoutOptions(8, dartsRemaining: 1)[0]);

        var final = GameReplay.Replay(config, players, throws);
        Assert.Equal(2L, final.WinnerId);
        Assert.Null(final.WinningTeamNumber);
        Assert.Equal([32, 0], final.X01Players.Select(p => p.RemainingScore));
        Assert.Equal(3, final.TurnIndex);
        Assert.Equal(2L, final.ActivePlayerId);
        Assert.Equal(["16", "8", "D4"], final.CurrentTurnDarts.Select(d => d.Text));
        Assert.Null(final.BustMessage);

        // Les lancers qui suivraient la victoire ne changent plus rien.
        Assert.Equal(final, GameReplay.Replay(config, players, [.. throws, D(20, 3), D(20, 3)]));

        var ranks = FinalRanking.Compute(config.GameType, final);
        Assert.Equal(1, ranks[2]);
        Assert.Equal(2, ranks[1]);
    }

    // -------------------------------------------------------------- Cricket

    [Fact]
    public void Une_partie_de_cricket_se_rejoue_jusqu_a_la_victoire()
    {
        ReplayPlayer[] players = [new(1, "Alice", "#FF0000"), new(2, "Bob", "#00FF00")];
        var config = new ReplayConfig(GameType.Cricket, 0, false);
        ReplayThrow[] throws =
        [
            D(20, 3), D(19, 3), D(18, 3),   // Alice ferme 20, 19, 18
            D(15, 3), D(15), D(15),         // Bob ferme le 15 puis marque 30
            D(17, 3), D(16, 3), D(15, 3),   // Alice ferme 17, 16, 15
            D(15), D(0), D(0),              // Bob : le 15 est fermé partout, plus rien à marquer
            D(25), D(25, 2), D(20, 3),      // Alice ferme le bull (en retard aux points), puis marque 60
        ];

        // Tout est fermé après le double bull, mais Alice a 0 point contre 30 : pas encore gagné.
        var allClosedButBehind = GameReplay.Replay(config, players, throws[..^1]);
        Assert.True(allClosedButBehind.CricketPlayers[0].IsAllClosed());
        Assert.Equal(0, allClosedButBehind.CricketPlayers[0].Score);
        Assert.Null(allClosedButBehind.WinnerId);
        Assert.Equal(1L, allClosedButBehind.ActivePlayerId);

        var final = GameReplay.Replay(config, players, throws);
        Assert.Equal(1L, final.WinnerId);
        Assert.Equal([60, 30], final.CricketPlayers.Select(p => p.Score));
        Assert.Equal(3, final.CricketPlayers[1].Marks[15]);
        Assert.Equal(0, final.CricketPlayers[1].Marks[20]);
        Assert.False(final.CricketPlayers[1].IsAllClosed());
        Assert.Equal(3, final.TurnIndex);
        Assert.Equal(["25", "D25", "T20"], final.CurrentTurnDarts.Select(d => d.Text));

        var ranks = FinalRanking.Compute(config.GameType, final);
        Assert.Equal(1, ranks[1]);
        Assert.Equal(2, ranks[2]);
    }

    // ------------------------------------------------------ Killer classique

    [Fact]
    public void Une_partie_de_killer_classique_se_rejoue_jusqu_au_dernier_survivant()
    {
        ReplayPlayer[] players =
        [
            new(1, "Alice", "#FF0000", KillerTargetNumber: 1),
            new(2, "Bob", "#00FF00", KillerTargetNumber: 2),
            new(3, "Chloé", "#0000FF", KillerTargetNumber: 3),
        ];
        var config = new ReplayConfig(GameType.Killer, 0, false);
        ReplayThrow[] throws =
        [
            // Tour 1
            D(1, 3), D(0), D(0),   // Alice : 3 barres, Killer
            D(2), D(2), D(0),      // Bob : 2 barres
            D(3, 3), D(0), D(0),   // Chloé : 3 barres, Killer
            // Tour 2
            D(2, 3), D(0), D(0),   // Alice tape le 2 en triple : Bob 2 -> -1, sorti
            D(1, 3), D(1),         // Chloé (Bob est sauté) : Alice 3 -> 0, puis 0 -> -1, sortie
        ];

        // Après la volée d'Alice : Bob est sorti, la main saute à Chloé.
        var afterBobOut = GameReplay.Replay(config, players, throws[..12]);
        Assert.True(afterBobOut.KillerPlayers[1].IsEliminated);
        Assert.Equal(3L, afterBobOut.ActivePlayerId);
        Assert.Equal(2, afterBobOut.TurnIndex);
        Assert.Equal([2L], afterBobOut.EliminationOrder);
        Assert.Null(afterBobOut.WinnerId);

        // Avant la dernière fléchette : Alice est à zéro barre, plus Killer, mais toujours en jeu.
        var beforeLastDart = GameReplay.Replay(config, players, throws[..^1]);
        Assert.Equal(0, beforeLastDart.KillerPlayers[0].Touches);
        Assert.False(beforeLastDart.KillerPlayers[0].IsKiller);
        Assert.False(beforeLastDart.KillerPlayers[0].IsEliminated);
        Assert.Null(beforeLastDart.WinnerId);

        var final = GameReplay.Replay(config, players, throws);
        Assert.Equal(3L, final.WinnerId);
        Assert.Null(final.WinningTeamNumber);
        Assert.Equal([2L, 1L], final.EliminationOrder);
        Assert.Equal(1, final.EliminationsByPlayer[1]);
        Assert.Equal(1, final.EliminationsByPlayer[3]);
        Assert.Equal(2, final.EliminationsByPlayer.Count);
        Assert.Equal([true, true, false], final.KillerPlayers.Select(p => p.IsEliminated));
        Assert.True(final.KillerPlayers[2].IsKiller);
        Assert.Equal(2, final.TurnIndex);
        Assert.Equal(["T1", "1"], final.CurrentTurnDarts.Select(d => d.Text));

        var ranks = FinalRanking.Compute(config.GameType, final);
        Assert.Equal(1, ranks[3]);
        Assert.Equal(2, ranks[1]); // dernière sortie : meilleure des perdants
        Assert.Equal(3, ranks[2]);
    }

    // -------------------------------------------------- Killer compétitif duo

    [Fact]
    public void Une_partie_de_killer_competitif_duo_se_rejoue_jusqu_a_la_derniere_equipe()
    {
        // Équipe 1 : Alice (1) et Bob (2). Équipe 2 : Chloé (3) et David (4).
        var alice = new ReplayPlayer(1, "Alice", "#F00", KillerTargetNumber: 1);
        var bob = new ReplayPlayer(2, "Bob", "#0F0", KillerTargetNumber: 2);
        var chloe = new ReplayPlayer(3, "Chloé", "#00F", KillerTargetNumber: 3);
        var david = new ReplayPlayer(4, "David", "#FF0", KillerTargetNumber: 4);
        ReplayPlayer[][] lineups = [[alice, bob], [chloe, david]];
        var roster = TeamOrder.InterleaveTeams<ReplayPlayer>(lineups);
        var teams = new Dictionary<long, int> { [1] = 1, [2] = 1, [3] = 2, [4] = 2 };
        var config = new ReplayConfig(GameType.KillerCompetitiveTeam, 0, false);

        Assert.Equal([1L, 3L, 2L, 4L], roster.Select(p => p.PlayerId));

        ReplayThrow[] throws =
        [
            D(3, 3), D(3, 2), D(4),   // Alice : le 3 de Chloé tombe (5 -> 0), David à 4
            D(1, 3), D(1, 2), D(4),   // Chloé lance toujours : le 1 d'Alice tombe, David soigné à 5
            D(1), D(2), D(4, 3),      // Bob : le 1 est à terre (sans effet), se soigne à 6, David à 2
            D(2, 3), D(2, 3),         // David : Bob 6 -> 3 -> 0, l'équipe 1 n'a plus de chiffre
        ];

        int Lives(ReplayResult r, long id) => r.KillerPlayers.First(p => p.PlayerId == id).Touches;

        // Après trois volées : un chiffre à terre de chaque côté, personne n'a gagné.
        var midGame = GameReplay.Replay(config, roster, throws[..9], teamByPlayerId: teams);
        Assert.Null(midGame.WinnerId);
        Assert.Equal([3L, 1L], midGame.EliminationOrder);
        Assert.Equal(0, Lives(midGame, 1));
        Assert.Equal(6, Lives(midGame, 2));
        Assert.Equal(0, Lives(midGame, 3));
        Assert.Equal(2, Lives(midGame, 4));
        Assert.Equal(4L, midGame.ActivePlayerId);
        Assert.Equal(1, midGame.TurnIndex);

        // Annuler la dernière fléchette rend ses trois vies à Bob et la partie reprend.
        var undone = GameReplay.Replay(config, roster, throws[..^1], teamByPlayerId: teams);
        Assert.Null(undone.WinnerId);
        Assert.Equal(3, Lives(undone, 2));
        Assert.Equal(4L, undone.ActivePlayerId);

        var final = GameReplay.Replay(config, roster, throws, teamByPlayerId: teams);
        Assert.Equal(4L, final.WinnerId);
        Assert.Equal(2, final.WinningTeamNumber);
        Assert.Equal([3L, 1L, 2L], final.EliminationOrder);
        Assert.Equal(1, final.EliminationsByPlayer[1]);
        Assert.Equal(1, final.EliminationsByPlayer[3]);
        Assert.Equal(1, final.EliminationsByPlayer[4]);
        Assert.False(final.EliminationsByPlayer.ContainsKey(2));
        Assert.Equal(2, Lives(final, 4));
        Assert.Equal(["T2", "T2"], final.CurrentTurnDarts.Select(d => d.Text));

        // L'équipe 2 gagne entière, Chloé comprise alors que son chiffre est tombé en premier.
        var ranks = FinalRanking.Compute(config.GameType, final, teams);
        Assert.Equal(1, ranks[3]);
        Assert.Equal(1, ranks[4]);
        Assert.Equal(2, ranks[1]);
        Assert.Equal(2, ranks[2]);
    }

    // ------------------------------------------------------------ 501 duo

    [Fact]
    public void Une_partie_de_501_duo_se_rejoue_jusqu_a_la_victoire_de_l_equipe()
    {
        ReplayPlayer[] roster =
        [
            new(1, "Alice", "#F00"), new(2, "Bob", "#0F0"), new(3, "Chloé", "#00F"), new(4, "Dan", "#FF0"),
        ];
        var teams = new Dictionary<long, int> { [1] = 1, [3] = 1, [2] = 2, [4] = 2 };
        var config = new ReplayConfig(GameType.X01Team, 501, DoubleOut: true);
        ReplayThrow[] throws =
        [
            D(20, 3), D(20, 3), D(20, 3),   // Alice : équipe 1 à 321
            D(20), D(20), D(20),            // Bob : équipe 2 à 441
            D(20, 3), D(20, 3), D(20, 3),   // Chloé : équipe 1 à 141
            D(19, 3), D(19, 3), D(19, 3),   // Dan : équipe 2 à 270
            D(20, 3), D(19, 3), D(12, 2),   // Alice : 141 = T20 T19 D12, gagné
        ];

        var beforeFinish = GameReplay.Replay(config, roster, throws[..12], teamByPlayerId: teams);
        Assert.Equal([141, 270, 141, 270], beforeFinish.X01Players.Select(p => p.RemainingScore));
        Assert.Equal(2, beforeFinish.TurnIndex);
        Assert.Equal("T20 T19 D12", CheckoutHelper.GetCheckoutOptions(141)[0]);

        var final = GameReplay.Replay(config, roster, throws, teamByPlayerId: teams);
        Assert.Equal(1L, final.WinnerId);
        Assert.Equal(1, final.WinningTeamNumber);
        Assert.Equal([0, 270, 0, 270], final.X01Players.Select(p => p.RemainingScore));

        var ranks = FinalRanking.Compute(config.GameType, final, teams);
        Assert.Equal(1, ranks[1]);
        Assert.Equal(1, ranks[3]);
        Assert.Equal(2, ranks[2]);
        Assert.Equal(2, ranks[4]);
    }
}
