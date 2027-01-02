using SambarreyDart.Domain.Entities;
using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

public class FinalRankingTests
{
    private static PlayerGameState X01(long playerId, int remaining) =>
        new(playerId, $"J{playerId}", "#FFFFFF", remaining, remaining);

    private static CricketPlayerState Cricket(long playerId, int score) =>
        new(playerId, $"J{playerId}", "#FFFFFF", score);

    private static KillerPlayerState Killer(long playerId, bool eliminated) =>
        new(playerId, $"J{playerId}", "#FFFFFF", TargetNumber: (int)playerId, IsEliminated: eliminated);

    [Fact]
    public void Le_x01_classe_le_vainqueur_premier_puis_les_scores_restants_les_plus_bas()
    {
        var result = new ReplayResult
        {
            X01Players = [X01(1, 120), X01(2, 0), X01(3, 40)],
            WinnerId = 2,
        };

        var ranks = FinalRanking.Compute(GameType.X01_301, result);

        Assert.Equal(1, ranks[2]);
        Assert.Equal(2, ranks[3]);
        Assert.Equal(3, ranks[1]);
    }

    [Fact]
    public void Le_cricket_classe_par_points_le_plus_haut_d_abord()
    {
        var result = new ReplayResult
        {
            CricketPlayers = [Cricket(1, 30), Cricket(2, 90), Cricket(3, 60)],
            WinnerId = 2,
        };

        var ranks = FinalRanking.Compute(GameType.Cricket, result);

        Assert.Equal(1, ranks[2]);
        Assert.Equal(2, ranks[3]);
        Assert.Equal(3, ranks[1]);
    }

    [Fact]
    public void Le_cricket_cut_throat_classe_les_points_les_plus_bas_d_abord()
    {
        // En cut-throat on encaisse les points des autres : moins on en a, mieux c'est.
        var result = new ReplayResult
        {
            CricketPlayers = [Cricket(1, 30), Cricket(2, 0), Cricket(3, 60)],
            WinnerId = 2,
        };

        var ranks = FinalRanking.Compute(GameType.Cricket, result, isCutThroat: true);

        Assert.Equal(1, ranks[2]);
        Assert.Equal(2, ranks[1]);
        Assert.Equal(3, ranks[3]);
    }

    [Fact]
    public void Le_vainqueur_du_cricket_passe_devant_un_score_plus_eleve()
    {
        // On peut gagner au Cricket standard en fermant tout sans avoir le plus
        // gros total : le vainqueur reste premier.
        var result = new ReplayResult
        {
            CricketPlayers = [Cricket(1, 200), Cricket(2, 50)],
            WinnerId = 2,
        };

        var ranks = FinalRanking.Compute(GameType.Cricket, result);

        Assert.Equal(1, ranks[2]);
        Assert.Equal(2, ranks[1]);
    }

    [Fact]
    public void Le_killer_classe_dans_l_ordre_inverse_des_eliminations()
    {
        var result = new ReplayResult
        {
            KillerPlayers = [Killer(1, eliminated: false), Killer(2, eliminated: true), Killer(3, eliminated: true)],
            WinnerId = 1,
            // 3 est sorti en premier, donc il finit dernier.
            EliminationOrder = [3, 2],
        };

        var ranks = FinalRanking.Compute(GameType.Killer, result);

        Assert.Equal(1, ranks[1]);
        Assert.Equal(2, ranks[2]);
        Assert.Equal(3, ranks[3]);
    }

    /// <summary>
    /// En duo, c'est le camp qui est classé, pas le lanceur.
    ///
    /// La victoire se déduit du rang (à la clôture de la partie) :
    /// seul le joueur qui avait sorti le dernier chiffre était 1er, donc seul
    /// lui repartait avec une victoire. Son coéquipier finissait 3e d'une partie
    /// qu'il venait de gagner.
    /// </summary>
    [Fact]
    public void Un_killer_duo_classe_toute_l_equipe_avec_son_vainqueur()
    {
        var result = new ReplayResult
        {
            KillerPlayers =
            [
                Killer(1, eliminated: false),   // équipe 1
                Killer(2, eliminated: true),    // équipe 1, chiffre tombé
                Killer(3, eliminated: true),    // équipe 2
                Killer(4, eliminated: true),    // équipe 2
            ],
            WinnerId = 1,
            // L'équipe 2 tombe en dernier (4), après le chiffre 2 de l'équipe 1.
            EliminationOrder = [2, 3, 4],
        };
        var teams = new Dictionary<long, int> { [1] = 1, [2] = 1, [3] = 2, [4] = 2 };

        var ranks = FinalRanking.Compute(GameType.KillerCompetitiveTeam, result, teams);

        Assert.Equal(1, ranks[1]);   // le vainqueur
        Assert.Equal(1, ranks[2]);   // son coéquipier gagne avec lui
        Assert.Equal(2, ranks[3]);
        Assert.Equal(2, ranks[4]);
    }

    [Fact]
    public void Une_partie_de_killer_interrompue_classe_les_survivants_devant_les_elimines()
    {
        var result = new ReplayResult
        {
            KillerPlayers = [Killer(1, eliminated: true), Killer(2, eliminated: false), Killer(3, eliminated: false)],
            // Personne n'a gagné : la partie s'est arrêtée en cours de route.
            WinnerId = null,
            EliminationOrder = [1],
        };

        var ranks = FinalRanking.Compute(GameType.Killer, result);

        // Les deux joueurs encore en vie passent devant, dans l'ordre de
        // passage ; le seul sorti ferme la marche.
        Assert.Equal(1, ranks[2]);
        Assert.Equal(2, ranks[3]);
        Assert.Equal(3, ranks[1]);
    }

    [Fact]
    public void Le_duo_donne_la_meme_place_aux_deux_coequipiers()
    {
        var result = new ReplayResult
        {
            // Les coéquipiers portent déjà le même score partagé.
            X01Players = [X01(1, 0), X01(2, 80), X01(3, 0), X01(4, 80)],
            WinnerId = 1,
            WinningTeamNumber = 1,
        };
        var teams = new Dictionary<long, int> { [1] = 1, [3] = 1, [2] = 2, [4] = 2 };

        var ranks = FinalRanking.Compute(GameType.X01Team, result, teamByPlayerId: teams);

        Assert.Equal(1, ranks[1]);
        Assert.Equal(1, ranks[3]);
        Assert.Equal(2, ranks[2]);
        Assert.Equal(2, ranks[4]);
    }

    [Fact]
    public void Les_scores_egaux_partagent_une_place_et_la_suivante_saute()
    {
        var result = new ReplayResult
        {
            X01Players = [X01(1, 0), X01(2, 50), X01(3, 50), X01(4, 90)],
            WinnerId = 1,
        };

        var ranks = FinalRanking.Compute(GameType.X01_301, result);

        Assert.Equal(1, ranks[1]);
        // Ex æquo à la deuxième place : personne n'est troisième.
        Assert.Equal(2, ranks[2]);
        Assert.Equal(2, ranks[3]);
        Assert.Equal(4, ranks[4]);
    }

    // ------------------------------------------------- Compléments (absents du Kotlin)

    [Fact]
    public void Sans_joueur_le_classement_est_vide()
    {
        Assert.Empty(FinalRanking.Compute(GameType.X01_501, new ReplayResult()));
        Assert.Empty(FinalRanking.Compute(GameType.Cricket, new ReplayResult()));
        Assert.Empty(FinalRanking.Compute(GameType.Killer, new ReplayResult()));
    }

    [Fact]
    public void La_composition_est_ignoree_hors_mode_duo()
    {
        // Une composition restée en mémoire ne doit pas regrouper une partie solo.
        var result = new ReplayResult
        {
            X01Players = [X01(1, 0), X01(2, 80), X01(3, 40)],
            WinnerId = 1,
        };
        var teams = new Dictionary<long, int> { [1] = 1, [2] = 1, [3] = 2 };

        var ranks = FinalRanking.Compute(GameType.X01_301, result, teams);

        Assert.Equal(1, ranks[1]);
        Assert.Equal(2, ranks[3]);
        Assert.Equal(3, ranks[2]);
    }

    [Fact]
    public void Une_partie_x01_interrompue_sans_vainqueur_classe_par_score_restant()
    {
        var result = new ReplayResult { X01Players = [X01(1, 120), X01(2, 60), X01(3, 60)] };

        var ranks = FinalRanking.Compute(GameType.X01_501, result);

        Assert.Equal(1, ranks[2]);
        Assert.Equal(1, ranks[3]);
        Assert.Equal(3, ranks[1]);
    }

    [Fact]
    public void Le_cricket_duo_classe_les_equipes_par_points()
    {
        var result = new ReplayResult
        {
            CricketPlayers = [Cricket(1, 40), Cricket(2, 75), Cricket(3, 40), Cricket(4, 75)],
            WinnerId = 4,
            WinningTeamNumber = 2,
        };
        var teams = new Dictionary<long, int> { [1] = 1, [3] = 1, [2] = 2, [4] = 2 };

        var ranks = FinalRanking.Compute(GameType.CricketTeam, result, teams);

        Assert.Equal(2, ranks[1]);
        Assert.Equal(2, ranks[3]);
        Assert.Equal(1, ranks[2]);
        Assert.Equal(1, ranks[4]);
    }
}
