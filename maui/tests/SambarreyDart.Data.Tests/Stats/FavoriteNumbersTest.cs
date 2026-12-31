using SambarreyDart.Data.Stats;

namespace SambarreyDart.Data.Tests.Stats;

/// <summary>
/// Le palmarès des chiffres, tel que le lisent la tablette et la page web.
///
/// Le tri est ici et pas dans SQL parce que les deux affichages doivent montrer
/// exactement la même liste : un départage qui diffère, et le même joueur
/// n'aurait pas le même chiffre fétiche selon l'écran.
/// </summary>
public class FavoriteNumbersTest
{
    private static List<PlayerNumberHits> Hits(long playerId, params (int Value, int Count)[] pairs) =>
        pairs.Select(pair => new PlayerNumberHits(playerId, pair.Value, pair.Count)).ToList();

    [Fact]
    public void Les_chiffres_reviennent_du_plus_lance_au_moins_lance()
    {
        var top = FavoriteNumbers.TopFor(Hits(1, (5, 2), (20, 9), (19, 4)), playerId: 1);

        Assert.Equal([20, 19, 5], top.Select(it => it.BaseValue));
    }

    [Fact]
    public void Une_egalite_est_tranchee_par_le_plus_grand_chiffre_pour_que_l_ordre_ne_bouge_jamais()
    {
        var top = FavoriteNumbers.TopFor(Hits(1, (3, 4), (18, 4)), playerId: 1);

        Assert.Equal([18, 3], top.Select(it => it.BaseValue));
    }

    [Fact]
    public void Les_flechettes_d_un_autre_joueur_n_entrent_jamais_dans_la_liste()
    {
        var top = FavoriteNumbers.TopFor([.. Hits(1, (20, 2)), .. Hits(2, (19, 50))], playerId: 1);

        Assert.Equal([20], top.Select(it => it.BaseValue));
    }

    [Fact]
    public void La_liste_est_coupee_a_la_longueur_demandee()
    {
        var everyNumber = Enumerable.Range(1, 20).Select(it => new PlayerNumberHits(1, it, it)).ToList();

        // Demandé court : on garde les plus lancés, pas les premiers venus.
        Assert.Equal(
            [20, 19, 18],
            FavoriteNumbers.TopFor(everyNumber, playerId: 1, limit: 3).Select(it => it.BaseValue));
    }

    [Fact]
    public void Le_regroupement_par_joueur_garde_chaque_liste_classee_pour_elle_meme()
    {
        var byPlayer = FavoriteNumbers.ByPlayer([.. Hits(1, (5, 1), (20, 3)), .. Hits(2, (19, 7))]);

        Assert.Equal([20, 5], byPlayer[1L].Select(it => it.BaseValue));
        Assert.Equal([19], byPlayer[2L].Select(it => it.BaseValue));
    }

    // ------------------------------------------------- Ajouts (non couverts avant)

    [Fact]
    public void Sans_limite_demandee_on_montre_six_chiffres()
    {
        var everyNumber = Enumerable.Range(1, 20).Select(it => new PlayerNumberHits(1, it, it)).ToList();

        Assert.Equal(6, FavoriteNumbers.TopCount);
        Assert.Equal([20, 19, 18, 17, 16, 15], FavoriteNumbers.TopFor(everyNumber, playerId: 1).Select(it => it.BaseValue));
    }

    [Fact]
    public void Un_chiffre_jamais_touche_n_entre_pas_au_palmares()
    {
        var top = FavoriteNumbers.TopFor(Hits(1, (20, 0), (5, 1)), playerId: 1);

        Assert.Equal([5], top.Select(it => it.BaseValue));
    }

    [Fact]
    public void Un_joueur_sans_flechette_a_un_palmares_vide_et_n_apparait_pas_dans_le_regroupement()
    {
        var hits = Hits(1, (20, 3));

        Assert.Empty(FavoriteNumbers.TopFor(hits, playerId: 2));
        Assert.Equal([1L], FavoriteNumbers.ByPlayer(hits).Keys);
    }
}
