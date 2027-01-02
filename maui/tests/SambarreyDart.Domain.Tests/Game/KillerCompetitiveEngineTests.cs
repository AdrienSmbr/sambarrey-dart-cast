using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

public class KillerCompetitiveEngineTests
{
    private const int StartingLives = KillerCompetitiveEngine.CompetitiveStartingLives;

    private static readonly ReplayPlayer Alice = new(1, "Alice", "#F00", KillerTargetNumber: 1);
    private static readonly ReplayPlayer Bob = new(2, "Bob", "#0F0", KillerTargetNumber: 2);
    private static readonly ReplayPlayer Chloe = new(3, "Chloé", "#00F", KillerTargetNumber: 3);

    private static readonly ReplayConfig Config = new(GameType.KillerCompetitive, 0, false);

    private static ReplayThrow T(int baseValue, int multiplier = 1) => new(0, baseValue, multiplier);

    [Fact]
    public void Tout_le_monde_demarre_avec_les_memes_vies_et_personne_n_est_killer()
    {
        var result = GameReplay.Replay(Config, [Alice, Bob], []);

        Assert.All(result.KillerPlayers, p => Assert.Equal(StartingLives, p.Touches));
        Assert.DoesNotContain(result.KillerPlayers, p => p.IsKiller);
    }

    [Fact]
    public void Toucher_le_chiffre_d_un_adversaire_lui_retire_des_vies_tout_de_suite()
    {
        var result = GameReplay.Replay(Config, [Alice, Bob], [T(2, 2)]);

        var bobState = result.KillerPlayers.First(p => p.PlayerId == Bob.PlayerId);
        Assert.Equal(StartingLives - 2, bobState.Touches);
    }

    [Fact]
    public void Toucher_son_propre_chiffre_soigne()
    {
        // Bob perd 2 vies, puis se soigne d'une à son tour.
        ReplayThrow[] throws = [T(2, 2), T(0), T(0), T(2)];

        var result = GameReplay.Replay(Config, [Alice, Bob], throws);

        var bobState = result.KillerPlayers.First(p => p.PlayerId == Bob.PlayerId);
        Assert.Equal(StartingLives - 1, bobState.Touches);
    }

    [Fact]
    public void Le_soin_n_a_pas_de_plafond_un_chiffre_peut_monter_bien_au_dela_de_neuf()
    {
        // Neuf triples sur le 1, mais la main tourne toutes les trois fléchettes :
        // Alice se soigne (+9), Bob tape le même chiffre et le lui reprend (-9),
        // Alice se resoigne (+9). Départ à 5 vies, donc 14 à l'arrivée, et non
        // un plafond quelconque : s'acharner sur son propre chiffre est la seule
        // façon de tenir, la brider punissait précisément qui joue ce jeu-là.
        var throws = Enumerable.Repeat(T(1, 3), 9).ToArray();

        var result = GameReplay.Replay(Config, [Alice, Bob], throws);

        var aliceState = result.KillerPlayers.First(p => p.PlayerId == Alice.PlayerId);
        Assert.Equal(14, aliceState.Touches);
    }

    [Fact]
    public void Tomber_a_court_de_vies_elimine_le_joueur_et_termine_la_partie()
    {
        // Alice vide les 5 vies de Bob : T2 (-3) puis D2 (-2).
        ReplayThrow[] throws = [T(2, 3), T(2, 2)];

        var result = GameReplay.Replay(Config, [Alice, Bob], throws);

        var bobState = result.KillerPlayers.First(p => p.PlayerId == Bob.PlayerId);
        Assert.True(bobState.IsEliminated);
        Assert.Equal(Alice.PlayerId, result.WinnerId);
    }

    [Fact]
    public void Pas_de_vainqueur_tant_que_plus_d_un_joueur_survit()
    {
        var result = GameReplay.Replay(Config, [Alice, Bob, Chloe], [T(2, 3)]);

        Assert.Null(result.WinnerId);
    }

    [Fact]
    public void Annuler_rend_les_vies_prises_par_la_flechette_annulee()
    {
        ReplayThrow[] throws = [T(2, 3), T(2, 2)];

        var undone = GameReplay.Replay(Config, [Alice, Bob], throws[..^1]);

        var bobState = undone.KillerPlayers.First(p => p.PlayerId == Bob.PlayerId);
        Assert.Equal(StartingLives - 3, bobState.Touches);
        Assert.False(bobState.IsEliminated);
    }

    // ------------------------------------------------- Compléments (absents du Kotlin)

    private static KillerPlayerState State(long id, int target, int lives = StartingLives, bool eliminated = false) =>
        new(id, $"J{id}", "#FFFFFF", target, lives, IsEliminated: eliminated);

    [Fact]
    public void Un_lanceur_inconnu_ne_change_rien_et_ne_designe_aucun_vainqueur()
    {
        KillerPlayerState[] players = [State(1, 1), State(2, 2, eliminated: true)];

        var (updated, winner) = KillerCompetitiveEngine.ProcessThrow(players, 99, 1, 3);

        Assert.Same(players, updated);
        Assert.Null(winner);
    }

    [Fact]
    public void Un_chiffre_que_personne_ne_porte_n_a_aucun_effet()
    {
        KillerPlayerState[] players = [State(1, 1), State(2, 2)];

        var (updated, winner) = KillerCompetitiveEngine.ProcessThrow(players, 1, 17, 3);

        Assert.Same(players, updated);
        Assert.Null(winner);
    }

    [Fact]
    public void Un_chiffre_deja_tombe_ne_peut_plus_etre_touche()
    {
        KillerPlayerState[] players = [State(1, 1), State(2, 2, lives: 0, eliminated: true), State(3, 3)];

        var (updated, winner) = KillerCompetitiveEngine.ProcessThrow(players, 1, 2, 3);

        Assert.Equal(0, updated[1].Touches);
        Assert.True(updated[1].IsEliminated);
        Assert.Null(winner);
    }

    [Fact]
    public void Un_joueur_seul_n_est_jamais_declare_vainqueur()
    {
        KillerPlayerState[] players = [State(1, 1)];

        var (_, winner) = KillerCompetitiveEngine.ProcessThrow(players, 1, 1, 1);

        Assert.Null(winner);
    }

    [Fact]
    public void Un_camp_tient_tant_qu_un_de_ses_chiffres_est_debout()
    {
        var teams = new Dictionary<long, int> { [1] = 1, [2] = 1, [3] = 2, [4] = 2 };
        KillerPlayerState[] players =
        [
            State(1, 1, eliminated: true), State(2, 2),
            State(3, 3, eliminated: true), State(4, 4, eliminated: true),
        ];

        Assert.True(KillerCompetitiveEngine.IsCampAlive(players, 1, teams));
        Assert.False(KillerCompetitiveEngine.IsCampAlive(players, 3, teams));
        // Sans composition, chacun est son propre camp.
        Assert.False(KillerCompetitiveEngine.IsCampAlive(players, 1, null));
        Assert.True(KillerCompetitiveEngine.IsCampAlive(players, 2, null));
    }
}
