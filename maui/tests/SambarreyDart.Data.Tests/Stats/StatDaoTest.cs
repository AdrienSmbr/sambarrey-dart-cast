using Microsoft.Data.Sqlite;
using SambarreyDart.Data.Stats;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests.Stats;

/// <summary>
/// Ce que les tests repris de l'ancienne app ne couvraient pas : les départages
/// du tri, les replis de la requête et la lecture brute des lignes.
/// </summary>
public class StatDaoTest : StatsDatabaseTest
{
    // ------------------------------------------------------------------ TRI

    /// <summary>
    /// À égalité de victoires, c'est le score de podium qui départage (3 points la 1re place,
    /// 2 la 2e, 1 la 3e), et non la seule 2e place.
    /// </summary>
    [Fact]
    public void A_victoires_egales_les_points_de_podium_departagent_pas_la_seule_deuxieme_place()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var pere = AddPlayer("Pere");
        var mere = AddPlayer("Mere");

        // Mere gagne tout. Adrien finit une fois deuxième, Laura deux fois,
        // Pere trois fois troisième sans jamais faire mieux.
        CompletedMatch(
            GameType.X01_301, [adrien, pere, mere], winnerId: mere,
            finalRanks: new Dictionary<long, int> { [mere] = 1, [adrien] = 2, [pere] = 3 });
        CompletedMatch(
            GameType.X01_301, [laura, pere, mere], winnerId: mere,
            finalRanks: new Dictionary<long, int> { [mere] = 1, [laura] = 2, [pere] = 3 });
        CompletedMatch(
            GameType.X01_301, [laura, pere, mere], winnerId: mere,
            finalRanks: new Dictionary<long, int> { [mere] = 1, [laura] = 2, [pere] = 3 });

        // Laura 4 points, Pere 3 points, Adrien 2 points : les trois troisièmes
        // places de Pere passent devant la deuxième place d'Adrien.
        Assert.Equal(["Mere", "Laura", "Pere", "Adrien"], Leaderboard().Select(it => it.Name));
        Assert.Equal(3, StatsOf("Pere").PodiumPoints);
        Assert.Equal(2, StatsOf("Adrien").PodiumPoints);
    }

    [Fact]
    public void A_bilan_de_podium_egal_celui_qui_a_le_plus_joue_passe_devant()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var pere = AddPlayer("Pere");

        // Aucun rang figé (parties anciennes) : seuls les nombres de parties diffèrent.
        CompletedMatch(GameType.Cricket, [laura, pere], winnerId: pere);
        CompletedMatch(GameType.Cricket, [laura, adrien], winnerId: adrien);

        Assert.Equal(["Laura", "Adrien", "Pere"], Leaderboard().Select(it => it.Name));
    }

    [Fact]
    public void A_bilan_identique_le_nom_departage_sans_tenir_compte_de_la_casse()
    {
        AddPlayer("bob");
        AddPlayer("Zoe");
        AddPlayer("Alice");
        AddPlayer("adrien");

        Assert.Equal(["adrien", "Alice", "bob", "Zoe"], Leaderboard().Select(it => it.Name));
    }

    // -------------------------------------------------------------- GÉNÉRAL

    [Fact]
    public void Les_lignes_portent_l_identite_du_joueur()
    {
        var adrien = AddPlayer("Adrien", "#FF7E57C2");

        var stats = Assert.Single(Leaderboard());

        Assert.Equal(adrien, stats.PlayerId);
        Assert.Equal("Adrien", stats.Name);
        Assert.Equal("#FF7E57C2", stats.AvatarColorHex);
    }

    [Fact]
    public void Une_partie_abandonnee_ne_compte_pas_comme_jouee()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CreateMatch(GameType.X01_301, 301, true, [adrien]);
        Execute("UPDATE matches SET status = 'ABANDONED' WHERE id = $id", ("$id", matchId));

        Assert.Equal(0, StatsOf("Adrien").GamesPlayed);
    }

    [Fact]
    public void Les_flechettes_d_une_partie_en_cours_comptent_dans_le_total_lance()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CreateMatch(GameType.X01_301, 301, true, [adrien]);
        PlayTurn(matchId, adrien, 1, [(20, 1), (5, 1)]);

        var stats = StatsOf("Adrien");
        Assert.Equal(0, stats.GamesPlayed);
        // C'est un compteur de fléchettes lancées, pas un résultat.
        Assert.Equal(2, stats.TotalDarts);
        Assert.Equal(2, stats.X01TotalThrows);
    }

    [Fact]
    public void A_egalite_de_touches_le_plus_grand_chiffre_est_le_favori()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CompletedMatch(GameType.X01_301, [adrien], winnerId: adrien);
        PlayTurn(matchId, adrien, 1, [(5, 1), (18, 1), (5, 1)]);
        PlayTurn(matchId, adrien, 2, [(18, 3), (0, 1), (0, 1)]);

        var stats = StatsOf("Adrien");
        Assert.Equal(18, stats.FavoriteNumber);
        Assert.Equal(2, stats.FavoriteNumberHits);
    }

    [Fact]
    public void Un_joueur_qui_n_a_lance_que_des_rates_n_a_pas_de_chiffre_favori()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CompletedMatch(GameType.X01_301, [adrien], winnerId: adrien);
        PlayTurn(matchId, adrien, 1, [(0, 1), (0, 1), (0, 1)]);

        var stats = StatsOf("Adrien");
        Assert.Equal(0, stats.FavoriteNumber);
        Assert.Equal(0, stats.FavoriteNumberHits);
        Assert.Equal(0f, stats.FavoriteNumberRatio, 0.001f);
        Assert.Empty(Dao.GetNumberHits());
    }

    /// <summary>
    /// <c>endedAt</c> reste nul sur les parties reprises d'une base plus ancienne :
    /// la série se range alors sur la date de création.
    /// </summary>
    [Fact]
    public void Sans_date_de_fin_la_serie_se_range_sur_la_date_de_creation()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        long[] players = [adrien, laura];

        var defaite = CompletedMatch(GameType.X01_301, players, winnerId: laura);
        var victoire = CompletedMatch(GameType.X01_301, players, winnerId: adrien);
        var ancienne = CompletedMatch(GameType.X01_301, players, winnerId: adrien);
        Execute("UPDATE matches SET createdAt = 2000, endedAt = NULL WHERE id = $id", ("$id", defaite));
        Execute("UPDATE matches SET createdAt = 3000, endedAt = NULL WHERE id = $id", ("$id", victoire));
        // Gagnée avant la défaite : elle ne fait plus partie de la série en cours.
        Execute("UPDATE matches SET createdAt = 1000, endedAt = NULL WHERE id = $id", ("$id", ancienne));

        Assert.Equal(1, StatsOf("Adrien").CurrentWinStreak);
        Assert.Equal(2, StatsOf("Adrien").TotalWins);
    }

    // ------------------------------------------------------------------- X01

    [Fact]
    public void Les_trois_formats_de_X01_alimentent_les_memes_statistiques()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");

        var m301 = CompletedMatch(GameType.X01_301, [adrien], winnerId: adrien);
        var m501 = CompletedMatch(GameType.X01_501, [adrien], winnerId: adrien);
        var duo = CompletedMatch(
            GameType.X01Team, [adrien, laura], winnerId: adrien,
            teamByPlayerId: new Dictionary<long, int> { [adrien] = 1, [laura] = 2 });
        PlayTurn(m301, adrien, 1, [(20, 1), (20, 2), (0, 1)]);
        PlayTurn(m501, adrien, 1, [(19, 3)]);
        PlayTurn(duo, adrien, 1, [(1, 1), (1, 1), (1, 1)]);

        var stats = StatsOf("Adrien");
        Assert.Equal(3, stats.X01Wins);
        Assert.Equal(7, stats.X01TotalThrows);
        Assert.Equal(60 + 57 + 3, stats.X01ScoredPoints);
        Assert.Equal(1, stats.X01DoubleCount);
        Assert.Equal(1, stats.X01TripleCount);
        Assert.Equal(60, stats.BestTurnScore);
        Assert.Equal(57, stats.BestDartScore);
        // La victoire en une fléchette au 501 est la plus rapide, tous formats confondus.
        Assert.Equal(1, stats.X01FastestWinDarts);
        Assert.Equal(60, stats.X01BestCheckout);
    }

    [Fact]
    public void Une_volee_de_deux_flechettes_a_zero_n_est_pas_une_volee_a_vide()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CompletedMatch(GameType.X01_301, [adrien], winnerId: adrien);
        PlayTurn(matchId, adrien, 1, [(0, 1), (0, 1)]);

        var stats = StatsOf("Adrien");
        Assert.Equal(0, stats.X01EmptyTurns);
        Assert.Equal(0, stats.TotalEmptyTurns);
        Assert.Equal(2, stats.X01ZeroThrows);
    }

    [Fact]
    public void Les_flechettes_d_un_autre_jeu_ne_comptent_pas_au_X01()
    {
        var adrien = AddPlayer("Adrien");
        var cricket = CompletedMatch(GameType.Cricket, [adrien], winnerId: adrien);
        var killer = CompletedMatch(GameType.Killer, [adrien], winnerId: adrien);
        PlayTurn(cricket, adrien, 1, [(20, 3), (20, 3), (20, 3)]);
        PlayTurn(killer, adrien, 1, [(20, 3), (20, 3), (20, 3)]);

        var stats = StatsOf("Adrien");
        Assert.Equal(0, stats.X01TotalThrows);
        Assert.Equal(0, stats.X01ScoredPoints);
        Assert.Equal(0, stats.X01Turns180);
        Assert.Equal(0, stats.X01TripleTwenty);
        Assert.Equal(0, stats.BestTurnScore);
        Assert.Equal(0f, stats.X01PPD, 0.001f);
        Assert.Equal(3, stats.CricketTotalHits);
        Assert.Equal(3, stats.KillerTotalThrows);
        Assert.Equal(6, stats.TotalDarts);
    }

    // ---------------------------------------------------------------- KILLER

    [Fact]
    public void Tant_qu_aucun_chiffre_n_est_tire_aucune_flechette_de_Killer_n_est_utile()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var matchId = CompletedMatch(GameType.Killer, [adrien, laura], winnerId: adrien);

        // Chiffres encore à 0 (pas tirés) : un raté (0) ne doit pas passer pour une touche.
        PlayTurn(matchId, adrien, 1, [(0, 1), (0, 1), (7, 1)]);

        var stats = StatsOf("Adrien");
        Assert.Equal(0, stats.KillerOwnHits);
        Assert.Equal(0, stats.KillerHitsOnOpponents);
        Assert.Equal(1, stats.KillerEmptyTurns);
        Assert.Equal(100f, stats.KillerEmptyTurnRatio, 0.001f);
        Assert.Equal(0f, stats.KillerAccuracy, 0.001f);
    }

    [Fact]
    public void Deux_joueurs_au_meme_chiffre_son_propre_chiffre_n_est_compte_qu_une_fois()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var matchId = CompletedMatch(GameType.KillerCompetitive, [adrien, laura], winnerId: adrien);
        SetKillerTargetNumber(matchId, adrien, 7);
        SetKillerTargetNumber(matchId, laura, 7);

        PlayTurn(matchId, adrien, 1, [(7, 1), (7, 1), (3, 1)]);

        var stats = StatsOf("Adrien");
        // Le sien est exclu des chiffres adverses : le total ne dépasse jamais les fléchettes lancées.
        Assert.Equal(2, stats.KillerOwnHits);
        Assert.Equal(0, stats.KillerHitsOnOpponents);
        Assert.Equal(2, stats.KillerUsefulThrows);
    }

    // ---------------------------------------------------- CHIFFRES TOUCHÉS

    [Fact]
    public void Le_decompte_des_chiffres_sort_du_plus_touche_au_moins_touche_tous_joueurs_meles()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var matchId = CompletedMatch(GameType.X01_301, [adrien, laura], winnerId: adrien);
        PlayTurn(matchId, adrien, 1, [(20, 1), (20, 3), (5, 1)]);
        PlayTurn(matchId, laura, 1, [(19, 1), (19, 1), (19, 2)]);
        PlayTurn(matchId, laura, 2, [(7, 1), (0, 1), (0, 1)]);

        Assert.Equal(
            [
                new PlayerNumberHits(laura, 19, 3),
                new PlayerNumberHits(adrien, 20, 2),
                new PlayerNumberHits(laura, 7, 1),
                new PlayerNumberHits(adrien, 5, 1),
            ],
            Dao.GetNumberHits());
    }

    // ------------------------------------------------------------ DIVERS

    [Fact]
    public void Le_DAO_s_ouvre_sur_une_connexion_comme_sur_la_base()
    {
        AddPlayer("Adrien");

        var surConnexion = new StatDao(Db.Connection);

        Assert.Equal(Dao.GetLeaderboardStats(), surConnexion.GetLeaderboardStats());
        Assert.Throws<ArgumentNullException>(() => new StatDao((SqliteConnection)null!));
        Assert.Throws<ArgumentNullException>(() => new StatDao((DartDatabase)null!));
    }

    [Fact]
    public void Une_base_sans_joueur_donne_un_classement_vide()
    {
        Assert.Empty(Dao.GetLeaderboardStats());
        Assert.Empty(Dao.GetNumberHits());
    }
}
