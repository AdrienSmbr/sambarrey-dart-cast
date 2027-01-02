using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

public class KillerEngineTests
{
    private static readonly ReplayPlayer Alice = new(1, "Alice", "#F00", KillerTargetNumber: 1);
    private static readonly ReplayPlayer Bob = new(2, "Bob", "#0F0", KillerTargetNumber: 2);

    private static readonly ReplayConfig Config = new(GameType.Killer, 0, false);

    private static ReplayThrow T(int baseValue, int multiplier = 1) => new(0, baseValue, multiplier);

    private static ReplayThrow[] Times(int count, ReplayThrow dart) => Enumerable.Repeat(dart, count).ToArray();

    // Tours 1 et 2 : chacun tape 3 fois son propre chiffre pour devenir Killer.
    private static readonly ReplayThrow[] AliceBecomesKiller = Times(3, T(1)); // tour 1, Alice active
    private static readonly ReplayThrow[] BobBecomesKiller = Times(3, T(2));   // tour 2, Bob actif
    private static readonly ReplayThrow[] AliceMisses = Times(3, T(0));        // tour de remplissage, sans effet

    [Fact]
    public void Un_killer_qui_ramene_un_adversaire_a_exactement_zero_barre_ne_l_elimine_pas()
    {
        // Tour 4 : Bob (killer) tape 3 fois le chiffre d'Alice : 3 -> 2 -> 1 -> 0, pas éliminée.
        ReplayThrow[] throws = [.. AliceBecomesKiller, .. BobBecomesKiller, .. AliceMisses, .. Times(3, T(1))];

        var result = GameReplay.Replay(Config, [Alice, Bob], throws);

        var aliceState = result.KillerPlayers.First(p => p.PlayerId == Alice.PlayerId);
        Assert.Equal(0, aliceState.Touches);
        Assert.False(aliceState.IsEliminated);
    }

    [Fact]
    public void Un_killer_qui_fait_passer_un_adversaire_sous_zero_l_elimine()
    {
        // Tour 6 : Bob (killer) tape une fois de plus le chiffre d'Alice : 0 -> -1, éliminée.
        ReplayThrow[] throws =
        [
            .. AliceBecomesKiller, .. BobBecomesKiller, .. AliceMisses,
            .. Times(3, T(1)), .. AliceMisses, T(1),
        ];

        var result = GameReplay.Replay(Config, [Alice, Bob], throws);

        var aliceState = result.KillerPlayers.First(p => p.PlayerId == Alice.PlayerId);
        Assert.True(aliceState.IsEliminated);
        Assert.Equal(Bob.PlayerId, result.WinnerId);
    }

    [Fact]
    public void Un_gros_coup_qui_ramene_a_zero_n_elimine_pas_d_un_seul_tir()
    {
        // Tour 4 : Bob (killer) tape Alice (3 barres) en triple : 3 -> 0, pas encore éliminée
        // (le seuil est -1, pas 0, même pour un gros coup).
        ReplayThrow[] throws = [.. AliceBecomesKiller, .. BobBecomesKiller, .. AliceMisses, T(1, 3)];

        var result = GameReplay.Replay(Config, [Alice, Bob], throws);

        var aliceState = result.KillerPlayers.First(p => p.PlayerId == Alice.PlayerId);
        Assert.Equal(0, aliceState.Touches);
        Assert.False(aliceState.IsEliminated);
    }

    // ------------------------------------------------- Compléments (absents du Kotlin)

    private static KillerPlayerState State(
        long id, int target, int touches = 0, bool killer = false, bool eliminated = false) =>
        new(id, $"J{id}", "#FFFFFF", target, touches, killer, eliminated);

    [Fact]
    public void Un_killer_qui_touche_son_propre_chiffre_perd_une_barre_et_son_statut()
    {
        KillerPlayerState[] players = [State(1, 1, touches: 3, killer: true), State(2, 2)];

        // Même en triple, la pénalité n'est que d'une barre.
        var (updated, _) = KillerEngine.ProcessThrow(players, 1, 1, 3);

        Assert.Equal(2, updated[0].Touches);
        Assert.False(updated[0].IsKiller);
    }

    [Fact]
    public void Un_killer_au_dela_de_trois_barres_garde_son_statut_apres_la_penalite()
    {
        KillerPlayerState[] players = [State(1, 1, touches: 5, killer: true), State(2, 2)];

        var (updated, _) = KillerEngine.ProcessThrow(players, 1, 1, 1);

        Assert.Equal(4, updated[0].Touches);
        Assert.True(updated[0].IsKiller);
    }

    [Fact]
    public void Un_non_killer_qui_touche_un_adversaire_lui_rajoute_des_barres()
    {
        KillerPlayerState[] players = [State(1, 1), State(2, 2, touches: 1)];

        var (updated, winner) = KillerEngine.ProcessThrow(players, 1, 2, 2);

        Assert.Equal(3, updated[1].Touches);
        Assert.True(updated[1].IsKiller);
        Assert.Equal(0, updated[0].Touches);
        Assert.Null(winner);
    }

    [Fact]
    public void Un_killer_touche_garde_son_statut_tant_qu_il_lui_reste_trois_barres()
    {
        KillerPlayerState[] players = [State(1, 1, touches: 3, killer: true), State(2, 2, touches: 5, killer: true)];

        var (afterSingle, _) = KillerEngine.ProcessThrow(players, 1, 2, 1);
        var (afterTriple, _) = KillerEngine.ProcessThrow(players, 1, 2, 3);

        Assert.Equal(4, afterSingle[1].Touches);
        Assert.True(afterSingle[1].IsKiller);
        Assert.Equal(2, afterTriple[1].Touches);
        Assert.False(afterTriple[1].IsKiller);
    }

    [Fact]
    public void Un_lancer_manque_ou_un_chiffre_non_attribue_ne_change_rien()
    {
        KillerPlayerState[] players = [State(1, 1, touches: 3, killer: true), State(2, 2, touches: 1)];

        var (afterMiss, _) = KillerEngine.ProcessThrow(players, 1, 0, 1);
        var (afterStray, _) = KillerEngine.ProcessThrow(players, 1, 14, 3);

        Assert.Same(players, afterMiss);
        Assert.Equal(players, afterStray);
    }

    [Fact]
    public void Un_joueur_elimine_ne_peut_plus_agir()
    {
        KillerPlayerState[] players =
        [
            State(1, 1, eliminated: true), State(2, 2, touches: 1), State(3, 3),
        ];

        var (updated, winner) = KillerEngine.ProcessThrow(players, 1, 2, 3);

        Assert.Same(players, updated);
        Assert.Null(winner);
    }

    [Fact]
    public void Le_chiffre_d_un_joueur_elimine_ne_compte_plus()
    {
        KillerPlayerState[] players =
        [
            State(1, 1, touches: 3, killer: true), State(2, 2, eliminated: true), State(3, 3),
        ];

        var (updated, _) = KillerEngine.ProcessThrow(players, 1, 2, 3);

        Assert.Equal(players, updated);
    }

    [Fact]
    public void Un_lanceur_inconnu_ne_designe_aucun_vainqueur()
    {
        KillerPlayerState[] players = [State(1, 1), State(2, 2, eliminated: true)];

        var (updated, winner) = KillerEngine.ProcessThrow(players, 99, 1, 1);

        Assert.Same(players, updated);
        Assert.Null(winner);
    }
}
