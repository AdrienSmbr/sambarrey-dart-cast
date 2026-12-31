using SambarreyDart.Domain.Game;

namespace SambarreyDart.Domain.Tests.Game;

public class CricketEngineTests
{
    private static CricketPlayerState Player(long id, int score = 0, params (int Number, int Marks)[] marks)
    {
        var all = CricketEngine.TargetNumbers.ToDictionary(n => n, _ => 0);
        foreach (var (number, count) in marks) all[number] = count;
        return new CricketPlayerState(id, $"J{id}", "#FFFFFF", score, all);
    }

    /// <summary>Un joueur qui a tout fermé sauf les chiffres indiqués.</summary>
    private static CricketPlayerState AllClosedExcept(long id, int score, params int[] open)
    {
        var marks = CricketEngine.TargetNumbers.ToDictionary(n => n, n => open.Contains(n) ? 0 : 3);
        return new CricketPlayerState(id, $"J{id}", "#FFFFFF", score, marks);
    }

    [Fact]
    public void Les_cibles_sont_les_chiffres_de_15_a_20_et_le_bull()
    {
        Assert.Equal([20, 19, 18, 17, 16, 15, 25], CricketEngine.TargetNumbers);
    }

    [Fact]
    public void Un_joueur_demarre_sans_marque_ni_point()
    {
        var player = new CricketPlayerState(1, "Alice", "#FF0000");

        Assert.Equal(0, player.Score);
        Assert.Equal(7, player.Marks.Count);
        Assert.All(CricketEngine.TargetNumbers, n => Assert.Equal(0, player.Marks[n]));
        Assert.False(player.IsAllClosed());
        Assert.False(player.IsNumberClosed(20));
        // Un chiffre hors Cricket n'est jamais fermé.
        Assert.False(player.IsNumberClosed(7));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(14)]
    [InlineData(21)]
    public void Un_chiffre_hors_cricket_ne_change_rien(int baseValue)
    {
        CricketPlayerState[] players = [Player(1), Player(2)];

        var (updated, winner) = CricketEngine.ProcessThrow(players, 1, baseValue, 3, isCutThroat: false);

        Assert.Same(players, updated);
        Assert.Null(winner);
    }

    [Fact]
    public void Un_lanceur_inconnu_ne_change_rien()
    {
        CricketPlayerState[] players = [Player(1), Player(2)];

        var (updated, winner) = CricketEngine.ProcessThrow(players, 99, 20, 3, isCutThroat: false);

        Assert.Same(players, updated);
        Assert.Null(winner);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    public void Chaque_touche_pose_une_marque_sans_marquer_de_point_avant_la_fermeture(int multiplier, int expectedMarks)
    {
        CricketPlayerState[] players = [Player(1), Player(2)];

        var (updated, _) = CricketEngine.ProcessThrow(players, 1, 19, multiplier, isCutThroat: false);

        Assert.Equal(expectedMarks, updated[0].Marks[19]);
        Assert.Equal(0, updated[0].Score);
        Assert.Equal(0, updated[1].Marks[19]);
    }

    [Fact]
    public void Les_touches_au_dela_de_la_fermeture_marquent_des_points()
    {
        // Deux marques déjà posées : un triple ferme avec la première touche et marque les deux autres.
        CricketPlayerState[] players = [Player(1, 0, (18, 2)), Player(2)];

        var (updated, _) = CricketEngine.ProcessThrow(players, 1, 18, 3, isCutThroat: false);

        Assert.Equal(3, updated[0].Marks[18]);
        Assert.Equal(36, updated[0].Score);
        Assert.Equal(0, updated[1].Score);
    }

    [Fact]
    public void Un_chiffre_ferme_par_tous_les_adversaires_ne_rapporte_plus_rien()
    {
        CricketPlayerState[] players = [Player(1, 0, (20, 3)), Player(2, 0, (20, 3)), Player(3, 0, (20, 3))];

        var (updated, _) = CricketEngine.ProcessThrow(players, 1, 20, 3, isCutThroat: false);

        Assert.All(updated, p => Assert.Equal(0, p.Score));
    }

    [Fact]
    public void Un_seul_adversaire_encore_ouvert_suffit_pour_marquer()
    {
        CricketPlayerState[] players = [Player(1, 0, (20, 3)), Player(2, 0, (20, 3)), Player(3, 0, (20, 2))];

        var (updated, _) = CricketEngine.ProcessThrow(players, 1, 20, 1, isCutThroat: false);

        Assert.Equal(20, updated[0].Score);
    }

    [Fact]
    public void En_cut_throat_les_points_vont_aux_adversaires_qui_n_ont_pas_ferme()
    {
        CricketPlayerState[] players = [Player(1, 0, (20, 3)), Player(2, 5, (20, 3)), Player(3, 10, (20, 1))];

        var (updated, _) = CricketEngine.ProcessThrow(players, 1, 20, 2, isCutThroat: true);

        Assert.Equal(0, updated[0].Score);    // le lanceur n'encaisse rien
        Assert.Equal(5, updated[1].Score);    // a fermé le 20 : protégé
        Assert.Equal(50, updated[2].Score);   // encore ouvert : encaisse 2 x 20
    }

    [Fact]
    public void Le_bull_n_a_pas_de_triple_au_dela_du_double_on_retient_deux_touches()
    {
        CricketPlayerState[] players = [Player(1), Player(2)];

        var (updated, _) = CricketEngine.ProcessThrow(players, 1, 25, 3, isCutThroat: false);

        Assert.Equal(2, updated[0].Marks[25]);
        Assert.Equal(0, updated[0].Score);
    }

    [Fact]
    public void Le_double_bull_sur_un_bull_ferme_rapporte_cinquante()
    {
        CricketPlayerState[] players = [Player(1, 0, (25, 3)), Player(2)];

        var (updated, _) = CricketEngine.ProcessThrow(players, 1, 25, 2, isCutThroat: false);

        Assert.Equal(50, updated[0].Score);
    }

    [Fact]
    public void Tout_fermer_avec_au_moins_autant_de_points_que_les_autres_gagne()
    {
        CricketPlayerState[] players = [AllClosedExcept(1, 40, 25), Player(2, 40)];

        var (updated, winner) = CricketEngine.ProcessThrow(players, 1, 25, 3, isCutThroat: false);

        // Le triple bull ne vaut que deux touches : pas encore fermé.
        Assert.Null(winner);

        (updated, winner) = CricketEngine.ProcessThrow(updated, 1, 25, 1, isCutThroat: false);

        Assert.True(updated[0].IsAllClosed());
        Assert.Equal(1L, winner);
    }

    [Fact]
    public void Tout_fermer_en_retard_aux_points_ne_suffit_pas()
    {
        CricketPlayerState[] players = [AllClosedExcept(1, 10, 15), Player(2, 40)];

        var (updated, winner) = CricketEngine.ProcessThrow(players, 1, 15, 3, isCutThroat: false);

        Assert.True(updated[0].IsAllClosed());
        Assert.Null(winner);

        // Il lui faut rattraper son retard : deux 15 de plus font 40, à égalité, et c'est gagné.
        (updated, winner) = CricketEngine.ProcessThrow(updated, 1, 15, 2, isCutThroat: false);

        Assert.Equal(40, updated[0].Score);
        Assert.Equal(1L, winner);
    }

    [Fact]
    public void En_cut_throat_il_faut_tout_fermer_avec_le_score_le_plus_bas()
    {
        CricketPlayerState[] behind = [AllClosedExcept(1, 30, 15), Player(2, 10), Player(3, 60)];
        CricketPlayerState[] ahead = [AllClosedExcept(1, 10, 15), Player(2, 10), Player(3, 60)];

        var (_, loser) = CricketEngine.ProcessThrow(behind, 1, 15, 3, isCutThroat: true);
        var (_, winner) = CricketEngine.ProcessThrow(ahead, 1, 15, 3, isCutThroat: true);

        Assert.Null(loser);
        Assert.Equal(1L, winner);
    }

    [Fact]
    public void Seul_le_lanceur_peut_gagner_sur_sa_flechette()
    {
        // Le joueur 2 a déjà tout fermé et mène : il ne gagne pas sur le lancer d'un autre.
        CricketPlayerState[] players = [Player(1), AllClosedExcept(2, 100)];

        var (_, winner) = CricketEngine.ProcessThrow(players, 1, 20, 1, isCutThroat: false);

        Assert.Null(winner);
    }

    [Fact]
    public void Les_etats_d_origine_ne_sont_pas_modifies()
    {
        CricketPlayerState[] players = [Player(1), Player(2)];

        var (updated, _) = CricketEngine.ProcessThrow(players, 1, 20, 3, isCutThroat: false);

        Assert.Equal(0, players[0].Marks[20]);
        Assert.Equal(3, updated[0].Marks[20]);
        Assert.NotEqual(players[0], updated[0]);
        Assert.Same(players[1], updated[1]);
    }

    [Fact]
    public void Deux_etats_au_meme_contenu_sont_egaux()
    {
        var left = Player(1, 20, (20, 3), (19, 1));
        var right = Player(1, 20, (19, 1), (20, 3));

        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.NotEqual(left, Player(1, 20, (20, 3)));
        Assert.NotEqual(left, left with { Score = 21 });
    }
}
