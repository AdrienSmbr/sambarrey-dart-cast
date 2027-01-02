using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

public class GameReplayTests
{
    private static readonly ReplayPlayer Alice = new(1, "Alice", "#FF0000");
    private static readonly ReplayPlayer Bob = new(2, "Bob", "#00FF00");
    private static readonly ReplayPlayer Chloe = new(3, "Chloé", "#0000FF");

    private static ReplayConfig X01(int startingScore = 301, bool doubleOut = true) =>
        new(GameType.X01_301, startingScore, doubleOut);

    private static ReplayThrow T(long playerId, int baseValue, int multiplier = 1) =>
        new(playerId, baseValue, multiplier);

    // ------------------------------------------------------------------ X01

    [Fact]
    public void X01_garde_l_ordre_des_joueurs_configure_quels_que_soient_les_scores()
    {
        // Bob marque beaucoup plus qu'Alice : l'ordre ne doit pas bouger.
        ReplayThrow[] throws =
        [
            T(1, 1), T(1, 1), T(1, 1),
            T(2, 20, 3), T(2, 20, 3), T(2, 20, 3),
        ];

        var result = GameReplay.Replay(X01(), [Alice, Bob, Chloe], throws);

        Assert.Equal(["Alice", "Bob", "Chloé"], result.X01Players.Select(p => p.Name));
        Assert.Equal(Chloe.PlayerId, result.ActivePlayerId);
    }

    [Fact]
    public void X01_la_main_passe_au_joueur_suivant_apres_trois_flechettes()
    {
        ReplayThrow[] throws = [T(1, 20), T(1, 20), T(1, 20)];

        var result = GameReplay.Replay(X01(), [Alice, Bob], throws);

        Assert.Equal(Bob.PlayerId, result.ActivePlayerId);
        Assert.Equal(301 - 60, result.X01Players[0].RemainingScore);
        Assert.Empty(result.CurrentTurnDarts);
    }

    [Fact]
    public void Annuler_un_lancer_restaure_exactement_l_etat_precedent()
    {
        ReplayPlayer[] players = [Alice, Bob];
        ReplayThrow[] throws = [T(1, 20, 3), T(1, 19), T(1, 20)];

        var before = GameReplay.Replay(X01(), players, throws[..^1]);
        var after = GameReplay.Replay(X01(), players, throws);
        var undone = GameReplay.Replay(X01(), players, throws[..^1]);

        Assert.Equal(before, undone);
        Assert.True(before == undone);
        Assert.Equal(before.GetHashCode(), undone.GetHashCode());
        Assert.False(before == after);
        // Le score ne repart surtout pas du score de départ.
        Assert.Equal(301 - 60 - 19, undone.X01Players[0].RemainingScore);
    }

    [Fact]
    public void Annuler_la_troisieme_flechette_rend_la_volee_au_meme_joueur()
    {
        ReplayPlayer[] players = [Alice, Bob];
        ReplayThrow[] throws = [T(1, 20), T(1, 20), T(1, 20)];

        var afterUndo = GameReplay.Replay(X01(), players, throws[..^1]);

        Assert.Equal(Alice.PlayerId, afterUndo.ActivePlayerId);
        Assert.Equal(2, afterUndo.CurrentTurnDarts.Count);
    }

    [Fact]
    public void Un_bust_restaure_le_score_tenu_au_debut_de_la_volee()
    {
        ReplayPlayer[] players = [Alice, Bob];
        // Alice est à 50, marque 19 puis dépasse : elle doit revenir à 50.
        ReplayThrow[] throws = [T(1, 19), T(1, 20, 3)];

        var result = GameReplay.Replay(X01(startingScore: 50), players, throws);

        Assert.Equal(50, result.X01Players[0].RemainingScore);
        Assert.Equal(Bob.PlayerId, result.ActivePlayerId);
        Assert.NotNull(result.BustMessage);
    }

    [Fact]
    public void Laisser_un_en_double_out_est_un_bust()
    {
        var result = GameReplay.Replay(X01(startingScore: 21), [Alice, Bob], [T(1, 20)]);

        Assert.Equal(21, result.X01Players[0].RemainingScore);
        Assert.Contains("1", result.BustMessage!);
    }

    [Fact]
    public void Le_double_out_impose_de_finir_sur_un_double()
    {
        ReplayPlayer[] players = [Alice, Bob];
        var config = X01(startingScore: 40);

        var onSingle = GameReplay.Replay(config, players, [T(1, 20), T(1, 20)]);
        Assert.Null(onSingle.WinnerId);

        var onDouble = GameReplay.Replay(config, players, [T(1, 20, 2)]);
        Assert.Equal(Alice.PlayerId, onDouble.WinnerId);
    }

    [Fact]
    public void Une_finition_simple_gagne_quand_le_double_out_est_desactive()
    {
        var result = GameReplay.Replay(X01(startingScore: 20, doubleOut: false), [Alice, Bob], [T(1, 20)]);

        Assert.Equal(Alice.PlayerId, result.WinnerId);
    }

    // -------------------------------------------------------------- CRICKET

    [Fact]
    public void Le_cricket_ferme_un_chiffre_apres_trois_marques_puis_marque_des_points()
    {
        ReplayThrow[] throws = [T(1, 20, 3), T(1, 20)];

        var result = GameReplay.Replay(new ReplayConfig(GameType.Cricket, 0, false), [Alice, Bob], throws);

        var aliceState = result.CricketPlayers[0];
        Assert.True(aliceState.IsNumberClosed(20));
        Assert.Equal(20, aliceState.Score);
    }

    [Fact]
    public void Annuler_au_cricket_retire_les_marques_de_la_flechette_annulee()
    {
        var config = new ReplayConfig(GameType.Cricket, 0, false);
        ReplayThrow[] throws = [T(1, 20, 3), T(1, 19)];

        var undone = GameReplay.Replay(config, [Alice, Bob], throws[..^1]);

        Assert.Equal(0, undone.CricketPlayers[0].Marks[19]);
        Assert.Equal(3, undone.CricketPlayers[0].Marks[20]);
        Assert.Single(undone.CurrentTurnDarts);
    }

    [Fact]
    public void Le_cricket_garde_l_ordre_des_joueurs()
    {
        ReplayThrow[] throws = [T(3, 20, 3), T(3, 20, 3), T(3, 20, 3)];

        var result = GameReplay.Replay(new ReplayConfig(GameType.Cricket, 0, false), [Chloe, Alice, Bob], throws);

        Assert.Equal(["Chloé", "Alice", "Bob"], result.CricketPlayers.Select(p => p.Name));
        Assert.Equal(Alice.PlayerId, result.ActivePlayerId);
    }

    // --------------------------------------------------------------- KILLER

    private static ReplayPlayer[] KillerPlayers() =>
    [
        Alice with { KillerTargetNumber = 1 },
        Bob with { KillerTargetNumber = 2 },
        Chloe with { KillerTargetNumber = 3 },
    ];

    private static readonly ReplayConfig KillerConfig = new(GameType.Killer, 0, false);

    [Fact]
    public void La_phase_de_tirage_du_killer_ne_joue_aucun_lancer_tant_que_tous_les_chiffres_ne_sont_pas_tires()
    {
        ReplayPlayer[] players = [Alice with { KillerTargetNumber = 1 }, Bob];

        var result = GameReplay.Replay(KillerConfig, players, [T(1, 1, 3)]);

        Assert.Equal(0, result.KillerPlayers[0].Touches);
    }

    [Fact]
    public void On_devient_killer_apres_trois_touches_sur_son_propre_chiffre()
    {
        var result = GameReplay.Replay(KillerConfig, KillerPlayers(), [T(1, 1, 3)]);

        Assert.True(result.KillerPlayers[0].IsKiller);
    }

    [Fact]
    public void Annuler_au_killer_annule_la_promotion()
    {
        ReplayThrow[] throws = [T(1, 1), T(1, 1), T(1, 1)];

        var undone = GameReplay.Replay(KillerConfig, KillerPlayers(), throws[..^1]);

        Assert.False(undone.KillerPlayers[0].IsKiller);
        Assert.Equal(2, undone.KillerPlayers[0].Touches);
        Assert.Equal(Alice.PlayerId, undone.ActivePlayerId);
    }

    [Fact]
    public void Le_tour_du_killer_saute_les_elimines_et_garde_l_ordre()
    {
        // Alice devient Killer puis vide les barres de Bob, qui est éliminé.
        ReplayThrow[] throws =
        [
            T(1, 1, 3), T(1, 0), T(1, 0),   // tour d'Alice : elle devient Killer
            T(2, 2), T(2, 0), T(2, 0),      // tour de Bob : 1 barre
            T(3, 0), T(3, 0), T(3, 0),      // tour de Chloé : rien
            T(1, 2, 2), T(1, 0), T(1, 0),   // Alice double le chiffre de Bob (1 -> -1) : éliminé
        ];

        var result = GameReplay.Replay(KillerConfig, KillerPlayers(), throws);

        Assert.True(result.KillerPlayers.First(p => p.PlayerId == Bob.PlayerId).IsEliminated);
        Assert.Equal(["Alice", "Bob", "Chloé"], result.KillerPlayers.Select(p => p.Name));
        // Bob étant éliminé, le tour saute directement à Chloé.
        Assert.Equal(Chloe.PlayerId, result.ActivePlayerId);
    }

    [Fact]
    public void Le_killer_designe_un_vainqueur_quand_il_ne_reste_qu_un_joueur()
    {
        ReplayPlayer[] players = [Alice with { KillerTargetNumber = 1 }, Bob with { KillerTargetNumber = 2 }];
        ReplayThrow[] throws =
        [
            T(1, 1, 3), T(1, 0), T(1, 0),   // Alice Killer
            T(2, 2), T(2, 0), T(2, 0),      // Bob : 1 barre
            T(1, 2, 2),                     // Alice double le chiffre de Bob (1 -> -1) : élimine
        ];

        var result = GameReplay.Replay(KillerConfig, players, throws);

        Assert.Equal(Alice.PlayerId, result.WinnerId);
    }

    // ------------------------------------------------------------------ DUO

    private static readonly ReplayPlayer Dan = new(4, "Dan", "#FFFF00");

    /// <summary>Alice + Chloé contre Bob + Dan, en alternance dans l'ordre de passage.</summary>
    private static readonly ReplayPlayer[] DuoPlayers = [Alice, Bob, Chloe, Dan];

    private static readonly Dictionary<long, int> DuoTeams = new()
    {
        [Alice.PlayerId] = 1,
        [Chloe.PlayerId] = 1,
        [Bob.PlayerId] = 2,
        [Dan.PlayerId] = 2,
    };

    private static ReplayConfig DuoX01(int startingScore = 301, bool doubleOut = true) =>
        new(GameType.X01Team, startingScore, doubleOut);

    [Fact]
    public void En_duo_les_coequipiers_partagent_un_seul_score()
    {
        // Alice marque 60, puis Chloé (même équipe) marque 40 à son tour.
        ReplayThrow[] throws =
        [
            T(1, 20, 3), T(1, 0), T(1, 0),   // Alice : 60
            T(2, 0), T(2, 0), T(2, 0),       // Bob : rien
            T(3, 20, 2), T(3, 0), T(3, 0),   // Chloé : 40
        ];

        var result = GameReplay.Replay(DuoX01(), DuoPlayers, throws, teamByPlayerId: DuoTeams);

        int ScoreOf(long id) => result.X01Players.First(p => p.PlayerId == id).RemainingScore;
        // Les deux coéquipières affichent la même cagnotte : 301 - 60 - 40.
        Assert.Equal(201, ScoreOf(Alice.PlayerId));
        Assert.Equal(201, ScoreOf(Chloe.PlayerId));
        // L'équipe adverse n'a pas bougé.
        Assert.Equal(301, ScoreOf(Bob.PlayerId));
        Assert.Equal(301, ScoreOf(Dan.PlayerId));
    }

    [Fact]
    public void En_duo_la_rotation_se_fait_joueur_par_joueur_pas_equipe_par_equipe()
    {
        ReplayThrow[] throws = [T(1, 20), T(1, 20), T(1, 20)];

        var result = GameReplay.Replay(DuoX01(), DuoPlayers, throws, teamByPlayerId: DuoTeams);

        // Après la volée d'Alice, c'est à Bob (l'adversaire suivant dans l'ordre)
        // et pas à sa coéquipière Chloé.
        Assert.Equal(Bob.PlayerId, result.ActivePlayerId);
    }

    [Fact]
    public void En_duo_un_bust_restaure_le_score_que_l_equipe_tenait_au_debut_de_la_volee()
    {
        ReplayThrow[] throws =
        [
            T(1, 20, 3), T(1, 0), T(1, 0),   // Alice : l'équipe passe de 100 à 40
            T(2, 0), T(2, 0), T(2, 0),
            T(3, 20), T(3, 20, 3),           // Chloé : 20 encaissé, puis 60 qui dépasse
        ];

        var result = GameReplay.Replay(DuoX01(startingScore: 100), DuoPlayers, throws, teamByPlayerId: DuoTeams);

        // Le point de retour de Chloé est le score laissé par Alice (40), pas un
        // score qui lui serait propre : c'est bien la volée de l'équipe qui est annulée.
        Assert.Equal(40, result.X01Players.First(p => p.PlayerId == Alice.PlayerId).RemainingScore);
        Assert.Equal(40, result.X01Players.First(p => p.PlayerId == Chloe.PlayerId).RemainingScore);
        Assert.NotNull(result.BustMessage);
    }

    [Fact]
    public void En_duo_la_victoire_est_creditee_a_l_equipe()
    {
        ReplayThrow[] throws = [T(1, 20, 2), T(1, 20, 2), T(1, 5, 2)];

        var result = GameReplay.Replay(DuoX01(startingScore: 90), DuoPlayers, throws, teamByPlayerId: DuoTeams);

        Assert.Equal(Alice.PlayerId, result.WinnerId);
        Assert.Equal(1, result.WinningTeamNumber);
    }

    [Fact]
    public void Le_cricket_duo_partage_les_marques_entre_coequipiers()
    {
        ReplayThrow[] throws =
        [
            T(1, 20, 3), T(1, 0), T(1, 0),   // Alice ferme le 20 pour l'équipe 1
            T(2, 0), T(2, 0), T(2, 0),
            T(3, 20), T(3, 0), T(3, 0),      // Chloé marque sur un 20 déjà fermé
        ];

        var result = GameReplay.Replay(
            new ReplayConfig(GameType.CricketTeam, 0, false), DuoPlayers, throws, teamByPlayerId: DuoTeams);

        var chloeState = result.CricketPlayers.First(p => p.PlayerId == Chloe.PlayerId);
        var aliceState = result.CricketPlayers.First(p => p.PlayerId == Alice.PlayerId);
        // Le 20 fermé par Alice l'est aussi pour Chloé, et les points sont communs.
        Assert.True(chloeState.IsNumberClosed(20));
        Assert.Equal(aliceState.Score, chloeState.Score);
        Assert.Equal(20, chloeState.Score);
        // L'équipe adverse ne partage rien.
        Assert.False(result.CricketPlayers.First(p => p.PlayerId == Bob.PlayerId).IsNumberClosed(20));
    }

    // ------------------------------------------------- Compléments (absents du Kotlin)

    [Fact]
    public void Sans_joueur_le_rejeu_rend_un_etat_vide()
    {
        var result = GameReplay.Replay(X01(), [], [T(1, 20)]);

        Assert.Equal(new ReplayResult(), result);
        Assert.Equal(0L, result.ActivePlayerId);
        Assert.Equal(1, result.TurnIndex);
        Assert.Empty(result.X01Players);
    }

    [Fact]
    public void Le_numero_de_tour_avance_quand_la_main_revient_au_premier_joueur()
    {
        ReplayThrow[] throws =
        [
            T(1, 1), T(1, 1), T(1, 1),
            T(2, 1), T(2, 1), T(2, 1),
            T(1, 1),
        ];

        var afterFirstPlayer = GameReplay.Replay(X01(), [Alice, Bob], throws[..3]);
        var afterBothPlayers = GameReplay.Replay(X01(), [Alice, Bob], throws);

        Assert.Equal(1, afterFirstPlayer.TurnIndex);
        Assert.Equal(2, afterBothPlayers.TurnIndex);
        Assert.Equal(Alice.PlayerId, afterBothPlayers.ActivePlayerId);
    }

    [Fact]
    public void Le_message_de_bust_disparait_des_la_flechette_suivante()
    {
        // Alice dépasse à sa première fléchette, Bob joue ensuite normalement.
        var result = GameReplay.Replay(X01(startingScore: 50), [Alice, Bob], [T(1, 20, 3), T(2, 20)]);

        Assert.Null(result.BustMessage);
        Assert.Equal(50, result.X01Players[0].RemainingScore);
        Assert.Equal(30, result.X01Players[1].RemainingScore);
    }

    [Theory]
    [InlineData(40, 20, 2, true, 0, false, true, null)]
    [InlineData(40, 20, 1, true, 20, false, false, null)]
    [InlineData(21, 20, 1, true, 1, true, false, "Bust : impossible de laisser 1 en Double Out")]
    [InlineData(20, 20, 1, true, 0, true, false, "Bust : il faut finir sur un Double")]
    [InlineData(60, 20, 3, true, 0, true, false, "Bust : il faut finir sur un Double")]
    [InlineData(10, 20, 1, true, -10, true, false, "Bust : score dépassé !")]
    [InlineData(50, 25, 2, true, 0, false, true, null)]
    [InlineData(25, 25, 1, true, 0, true, false, "Bust : il faut finir sur un Double")]
    [InlineData(20, 20, 1, false, 0, false, true, null)]
    [InlineData(21, 20, 1, false, 1, false, false, null)]
    [InlineData(10, 20, 1, false, -10, true, false, "Bust : score dépassé !")]
    public void Les_regles_x01_d_une_flechette(
        int remaining, int baseValue, int multiplier, bool doubleOut,
        int expectedScore, bool expectedBust, bool expectedWinner, string? expectedMessage)
    {
        var outcome = GameReplay.EvaluateX01Throw(remaining, baseValue, multiplier, doubleOut);

        Assert.Equal(new X01Outcome(expectedScore, expectedBust, expectedWinner, expectedMessage), outcome);
    }

    [Fact]
    public void Le_cricket_passe_en_cut_throat_au_dela_de_deux_joueurs_par_defaut()
    {
        // Alice ferme le 20 puis marque : à trois, les points vont aux adversaires.
        ReplayThrow[] throws = [T(1, 20, 3), T(1, 20)];
        var config = new ReplayConfig(GameType.Cricket, 0, false);

        var result = GameReplay.Replay(config, [Alice, Bob, Chloe], throws);
        var forcedStandard = GameReplay.Replay(config, [Alice, Bob, Chloe], throws, isCutThroat: false);

        Assert.Equal([0, 20, 20], result.CricketPlayers.Select(p => p.Score));
        Assert.Equal([20, 0, 0], forcedStandard.CricketPlayers.Select(p => p.Score));
    }

    [Fact]
    public void Un_mode_duo_sans_composition_se_rejoue_comme_le_solo()
    {
        ReplayThrow[] throws = [T(1, 20, 3), T(1, 0), T(1, 0), T(2, 20)];

        var result = GameReplay.Replay(DuoX01(), DuoPlayers, throws);

        Assert.Equal([241, 281, 301, 301], result.X01Players.Select(p => p.RemainingScore));
        Assert.Null(result.WinningTeamNumber);
    }

    [Fact]
    public void Un_joueur_absent_de_la_composition_joue_dans_l_equipe_1()
    {
        // Dan n'a pas d'équipe : une composition incomplète ne casse rien.
        var teams = new Dictionary<long, int> { [1] = 1, [2] = 2, [3] = 1 };
        ReplayThrow[] throws =
        [
            T(1, 0), T(1, 0), T(1, 0),
            T(2, 0), T(2, 0), T(2, 0),
            T(3, 0), T(3, 0), T(3, 0),
            T(4, 20, 3),
        ];

        var result = GameReplay.Replay(DuoX01(), DuoPlayers, throws, teamByPlayerId: teams);

        Assert.Equal([241, 301, 241, 241], result.X01Players.Select(p => p.RemainingScore));
    }

    [Fact]
    public void Le_killer_note_l_ordre_des_sorties_et_qui_a_sorti_qui()
    {
        ReplayThrow[] throws =
        [
            T(1, 1, 3), T(1, 0), T(1, 0),   // Alice Killer
            T(2, 0), T(2, 0), T(2, 0),
            T(3, 0), T(3, 0), T(3, 0),
            T(1, 2), T(1, 3),               // Alice sort Bob puis Chloé, tous deux à 0 barre
        ];

        var result = GameReplay.Replay(KillerConfig, KillerPlayers(), throws);

        Assert.Equal([2L, 3L], result.EliminationOrder);
        Assert.Equal(2, result.EliminationsByPlayer[Alice.PlayerId]);
        Assert.Single(result.EliminationsByPlayer);
        Assert.Equal(Alice.PlayerId, result.WinnerId);
        Assert.Null(result.WinningTeamNumber);
    }
}
