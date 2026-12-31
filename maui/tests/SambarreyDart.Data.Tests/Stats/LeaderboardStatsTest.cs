using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Data.Tests.Stats;

/// <summary>
/// Le classement, tel qu'il sort réellement de SQLite.
///
/// C'est la requête la plus fragile du projet : des dizaines de sous-requêtes
/// corrélées qui alimentent à la fois l'écran Classement, le podium et la page
/// web publique. Une erreur y est invisible à la lecture et ne se voit qu'en
/// comparant des chiffres, d'où ces tests, qui jouent de vraies parties et
/// vérifient les totaux obtenus.
/// </summary>
public class LeaderboardStatsTest : StatsDatabaseTest
{
    [Fact]
    public void Un_joueur_qui_n_a_jamais_joue_apparait_avec_tout_a_zero()
    {
        AddPlayer("Adrien");

        var stats = StatsOf("Adrien");

        Assert.Equal(0, stats.GamesPlayed);
        Assert.Equal(0, stats.TotalWins);
        Assert.Equal(0f, stats.WinRatio, 0.001f);
        Assert.Equal(0, stats.PodiumFinishes);
    }

    [Fact]
    public void Seules_les_parties_terminees_sont_comptees()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");

        // Une partie terminée…
        CompletedMatch(GameType.X01_301, [adrien, laura], winnerId: adrien);
        // …et une laissée en cours, qui ne doit rien ajouter.
        CreateMatch(GameType.X01_301, 301, true, [adrien, laura]);

        Assert.Equal(1, StatsOf("Adrien").GamesPlayed);
        Assert.Equal(1, StatsOf("Laura").GamesPlayed);
    }

    [Fact]
    public void Les_victoires_sont_reparties_par_mode_de_jeu()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        long[] players = [adrien, laura];

        CompletedMatch(GameType.X01_501, players, winnerId: adrien);
        CompletedMatch(GameType.Cricket, players, winnerId: adrien);
        CompletedMatch(GameType.Killer, players, winnerId: laura);

        var stats = StatsOf("Adrien");
        Assert.Equal(3, stats.GamesPlayed);
        Assert.Equal(2, stats.TotalWins);
        Assert.Equal(1, stats.X01Wins);
        Assert.Equal(1, stats.CricketWins);
        Assert.Equal(0, stats.KillerWins);
        Assert.Equal(1, StatsOf("Laura").KillerWins);
    }

    [Fact]
    public void Le_ratio_de_victoires_est_un_pourcentage_des_parties_terminees()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        long[] players = [adrien, laura];

        CompletedMatch(GameType.X01_301, players, winnerId: adrien);
        CompletedMatch(GameType.X01_301, players, winnerId: adrien);
        CompletedMatch(GameType.X01_301, players, winnerId: laura);
        CompletedMatch(GameType.X01_301, players, winnerId: laura);

        Assert.Equal(50f, StatsOf("Adrien").WinRatio, 0.001f);
    }

    [Fact]
    public void Les_places_de_podium_et_leurs_points_sont_comptes_par_rang()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var pere = AddPlayer("Pere");
        long[] players = [adrien, laura, pere];

        CompletedMatch(
            GameType.X01_301, players, winnerId: adrien,
            finalRanks: new Dictionary<long, int> { [adrien] = 1, [laura] = 2, [pere] = 3 });
        CompletedMatch(
            GameType.X01_301, players, winnerId: laura,
            finalRanks: new Dictionary<long, int> { [laura] = 1, [pere] = 2, [adrien] = 3 });

        var stats = StatsOf("Adrien");
        Assert.Equal(1, stats.FirstPlaces);
        Assert.Equal(0, stats.SecondPlaces);
        Assert.Equal(1, stats.ThirdPlaces);
        Assert.Equal(2, stats.PodiumFinishes);
        // 3 points pour la victoire + 1 pour la troisième place.
        Assert.Equal(4, stats.PodiumPoints);
    }

    [Fact]
    public void Le_classement_est_ordonne_par_victoires_puis_par_places_de_podium()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var pere = AddPlayer("Pere");
        long[] players = [adrien, laura, pere];

        // Laura gagne deux fois, Pere une, Adrien jamais mais monte deux fois.
        CompletedMatch(
            GameType.X01_301, players, winnerId: laura,
            finalRanks: new Dictionary<long, int> { [laura] = 1, [adrien] = 2, [pere] = 3 });
        CompletedMatch(
            GameType.X01_301, players, winnerId: laura,
            finalRanks: new Dictionary<long, int> { [laura] = 1, [adrien] = 2, [pere] = 3 });
        CompletedMatch(
            GameType.X01_301, players, winnerId: pere,
            finalRanks: new Dictionary<long, int> { [pere] = 1, [laura] = 2, [adrien] = 3 });

        Assert.Equal(["Laura", "Pere", "Adrien"], Leaderboard().Select(it => it.Name));
    }

    // ------------------------------------------------------------------- X01

    [Fact]
    public void Les_moyennes_X01_viennent_des_flechettes_reellement_lancees()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CreateMatch(GameType.X01_501, 501, true, [adrien]);

        PlayTurn(matchId, adrien, 1, [(20, 3), (20, 1), (0, 1)]); // 60 + 20 + 0
        CompleteMatch(matchId, adrien, finalScore: 421);

        var stats = StatsOf("Adrien");
        Assert.Equal(3, stats.X01TotalThrows);
        // 80 points en 3 fléchettes.
        Assert.Equal(80f / 3f, stats.X01PPD, 0.01f);
        Assert.Equal(80f, stats.X01PPR, 0.01f);
        // La meilleure volée est le total des trois, la meilleure fléchette le
        // triple 20 tout seul : deux chiffres différents, longtemps confondus.
        Assert.Equal(80, stats.BestTurnScore);
        Assert.Equal(60, stats.BestDartScore);
        Assert.Equal(1, stats.X01TripleCount);
        Assert.Equal(1, stats.X01ZeroThrows);
        Assert.Equal(100f / 3f, stats.X01ZeroRatio, 0.01f);
    }

    [Fact]
    public void Une_volee_bustee_ne_marque_rien_mais_ses_flechettes_comptent_comme_lancees()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CreateMatch(GameType.X01_301, 301, true, [adrien]);

        PlayTurn(matchId, adrien, 1, [(20, 1), (20, 1), (20, 1)]);
        PlayTurn(matchId, adrien, 2, [(20, 3), (20, 3), (20, 3)], isBust: true);
        CompleteMatch(matchId, adrien, finalScore: 241);

        var stats = StatsOf("Adrien");
        Assert.Equal(6, stats.X01TotalThrows);
        Assert.Equal(1, stats.X01Busts);

        // La volée bustée est annulée en entier, y compris les deux fléchettes
        // qui précèdent celle qui a fait dépasser, alors qu'elles ne portent pas
        // le drapeau en base. 60 points marqués pour 6 fléchettes lancées.
        Assert.Equal(60, stats.X01ScoredPoints);
        Assert.Equal(10f, stats.X01PPD, 0.01f);
        Assert.Equal(30f, stats.X01PPR, 0.01f);

        // Et elle ne peut pas être la meilleure : elle n'a rien rapporté.
        Assert.Equal(60, stats.BestTurnScore);

        // La meilleure fléchette non plus : le T20 de la volée bustée n'a
        // jamais été retiré du score. La fiche affichait sinon « meilleure
        // fléchette 60 » au-dessus de « meilleure volée 60 » venue d'ailleurs,
        // deux chiffres qui ne parlaient pas de la même volée.
        Assert.Equal(20, stats.BestDartScore);

        // Les triples, eux, ont bien été touchés : ils décrivent le lancer.
        Assert.Equal(3, stats.X01TripleCount);
    }

    [Fact]
    public void Une_volee_X01_complete_a_zero_compte_comme_une_volee_a_vide()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CreateMatch(GameType.X01_301, 301, true, [adrien]);

        PlayTurn(matchId, adrien, 1, [(0, 1), (0, 1), (0, 1)]);
        PlayTurn(matchId, adrien, 2, [(0, 1), (5, 1), (0, 1)]);
        CompleteMatch(matchId, adrien, finalScore: 296);

        Assert.Equal(1, StatsOf("Adrien").X01EmptyTurns);
    }

    // --------------------------------------------------------------- CRICKET

    [Fact]
    public void Une_volee_de_Cricket_ne_touchant_aucune_cible_compte_comme_vide()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CreateMatch(GameType.Cricket, 0, true, [adrien]);

        PlayTurn(matchId, adrien, 1, [(3, 1), (4, 1), (7, 1)]);  // hors cible
        PlayTurn(matchId, adrien, 2, [(20, 3), (4, 1), (7, 1)]); // une cible touchée
        CompleteMatch(matchId, adrien, finalScore: 0);

        var stats = StatsOf("Adrien");
        Assert.Equal(6, stats.CricketTotalHits);
        Assert.Equal(1, stats.CricketEmptyTurns);
        Assert.Equal(1, stats.CricketTriples);
    }

    [Fact]
    public void Les_cibles_touchees_au_Cricket_comptent_les_flechettes_pas_les_volees_entieres()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CreateMatch(GameType.Cricket, 0, true, [adrien]);

        // Une volée à vide, puis une volée où une seule fléchette porte.
        PlayTurn(matchId, adrien, 1, [(3, 1), (4, 1), (7, 1)]);
        PlayTurn(matchId, adrien, 2, [(20, 3), (4, 1), (7, 1)]);
        CompleteMatch(matchId, adrien, finalScore: 0);

        var stats = StatsOf("Adrien");
        // Une seule fléchette a touché une cible. Déduire les volées à vide du
        // total créditait les trois fléchettes de la seconde volée.
        Assert.Equal(1, stats.CricketUsefulHits);
        Assert.Equal(6, stats.CricketTotalHits);
        Assert.Equal(1, stats.CricketEmptyTurns);
    }

    [Fact]
    public void Le_bull_compte_comme_une_cible_du_Cricket()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CreateMatch(GameType.Cricket, 0, true, [adrien]);

        PlayTurn(matchId, adrien, 1, [(25, 1), (3, 1), (4, 1)]);
        CompleteMatch(matchId, adrien, finalScore: 0);

        Assert.Equal(0, StatsOf("Adrien").CricketEmptyTurns);
    }

    // ---------------------------------------------------------------- KILLER

    [Fact]
    public void Une_volee_de_Killer_manquant_tous_les_chiffres_attribues_compte_comme_vide()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var matchId = CreateMatch(GameType.Killer, 0, true, [adrien, laura]);
        SetKillerTargetNumber(matchId, adrien, 7);
        SetKillerTargetNumber(matchId, laura, 12);

        PlayTurn(matchId, adrien, 1, [(3, 1), (4, 1), (5, 1)]);  // aucun chiffre attribué
        PlayTurn(matchId, adrien, 2, [(12, 1), (4, 1), (5, 1)]); // touche le chiffre de Laura
        CompleteMatch(matchId, adrien, finalScore: 0);

        var stats = StatsOf("Adrien");
        Assert.Equal(6, stats.KillerTotalThrows);
        Assert.Equal(1, stats.KillerEmptyTurns);
    }

    [Fact]
    public void Les_eliminations_au_Killer_s_additionnent_d_une_partie_a_l_autre()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var pere = AddPlayer("Pere");
        long[] players = [adrien, laura, pere];

        // Adrien gagne en sortant les deux autres.
        CompletedMatch(
            GameType.Killer, players, winnerId: adrien,
            killerOutcomes: new Dictionary<long, KillerBilan>
            {
                [adrien] = new(Eliminations: 2, WasEliminated: false),
                [laura] = new(Eliminations: 0, WasEliminated: true),
                [pere] = new(Eliminations: 0, WasEliminated: true),
            });
        // Puis Laura gagne, Adrien sortant Pere au passage avant de tomber.
        CompletedMatch(
            GameType.KillerCompetitive, players, winnerId: laura,
            killerOutcomes: new Dictionary<long, KillerBilan>
            {
                [laura] = new(Eliminations: 1, WasEliminated: false),
                [adrien] = new(Eliminations: 1, WasEliminated: true),
                [pere] = new(Eliminations: 0, WasEliminated: true),
            });

        var stats = StatsOf("Adrien");
        Assert.Equal(3, stats.KillerEliminations);
        Assert.Equal(1, stats.KillerTimesEliminated);
        Assert.Equal(3f, stats.KillerEliminationRatio, 0.001f);

        // Jamais sorti personne, sorti deux fois.
        var pereStats = StatsOf("Pere");
        Assert.Equal(0, pereStats.KillerEliminations);
        Assert.Equal(2, pereStats.KillerTimesEliminated);
        Assert.Equal(0f, pereStats.KillerEliminationRatio, 0.001f);

        // Laura a gagné la seconde en sortant Adrien, mais elle était tombée
        // dans la première : une victoire n'efface pas une élimination subie.
        var lauraStats = StatsOf("Laura");
        Assert.Equal(1, lauraStats.KillerEliminations);
        Assert.Equal(1, lauraStats.KillerTimesEliminated);
    }

    [Fact]
    public void Un_tueur_jamais_sorti_garde_ses_eliminations_comme_ratio()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var pere = AddPlayer("Pere");

        // Adrien sort les deux autres sans jamais tomber : aucune division
        // possible, le ratio vaut le nombre d'éliminations plutôt qu'un infini.
        CompletedMatch(
            GameType.Killer, [adrien, laura, pere], winnerId: adrien,
            killerOutcomes: new Dictionary<long, KillerBilan>
            {
                [adrien] = new(Eliminations: 2, WasEliminated: false),
                [laura] = new(Eliminations: 0, WasEliminated: true),
                [pere] = new(Eliminations: 0, WasEliminated: true),
            });

        var stats = StatsOf("Adrien");
        Assert.Equal(0, stats.KillerTimesEliminated);
        Assert.Equal(2f, stats.KillerEliminationRatio, 0.001f);
    }

    [Fact]
    public void Rouvrir_une_partie_de_Killer_efface_ses_eliminations_figees()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var outcomes = new Dictionary<long, KillerBilan>
        {
            [adrien] = new(Eliminations: 1, WasEliminated: false),
            [laura] = new(Eliminations: 0, WasEliminated: true),
        };

        var matchId = CompletedMatch(GameType.Killer, [adrien, laura], winnerId: adrien, killerOutcomes: outcomes);
        Assert.Equal(1, StatsOf("Adrien").KillerEliminations);

        // Rouvrir puis reclôturer ne doit pas cumuler deux fois la même sortie.
        // On reprend les deux instructions de l'annulation du lancer gagnant,
        // sans supprimer de lancer : c'est la remise à zéro qui est en cause ici.
        ReopenMatch(matchId);
        ClearWinners(matchId);
        Assert.Equal(0, StatsOf("Adrien").KillerEliminations);
        CompleteMatch(matchId, winnerId: adrien, finalScore: 0, killerOutcomes: outcomes);

        Assert.Equal(1, StatsOf("Adrien").KillerEliminations);
        Assert.Equal(1, StatsOf("Laura").KillerTimesEliminated);
    }

    // ------------------------------------------------------------------- DUO

    [Fact]
    public void En_duo_les_deux_coequipiers_sont_credites_de_la_victoire()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var pere = AddPlayer("Pere");
        var mere = AddPlayer("Mere");

        CompletedMatch(
            GameType.X01Team,
            [adrien, laura, pere, mere],
            winnerId: adrien,
            finalRanks: new Dictionary<long, int> { [adrien] = 1, [laura] = 1, [pere] = 2, [mere] = 2 },
            teamByPlayerId: new Dictionary<long, int> { [adrien] = 1, [laura] = 1, [pere] = 2, [mere] = 2 });

        // Laura n'a pas lancé la fléchette gagnante mais gagne quand même.
        var lauraStats = StatsOf("Laura");
        Assert.Equal(1, lauraStats.TotalWins);
        Assert.Equal(1, lauraStats.DuoWins);
        Assert.Equal(1, lauraStats.DuoGamesPlayed);
        Assert.Equal(1, lauraStats.FirstPlaces);
        Assert.Equal(0, StatsOf("Pere").TotalWins);
        Assert.Equal(1, StatsOf("Pere").DuoGamesPlayed);
    }

    [Fact]
    public void Les_coequipiers_de_duo_sont_comptes_une_fois_par_coequipier_distinct()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var pere = AddPlayer("Pere");
        var mere = AddPlayer("Mere");
        long[] four = [adrien, laura, pere, mere];

        // Deux parties avec Laura, une avec Pere : deux coéquipiers différents.
        for (var i = 0; i < 2; i++)
        {
            CompletedMatch(
                GameType.X01Team, four, winnerId: adrien,
                teamByPlayerId: new Dictionary<long, int> { [adrien] = 1, [laura] = 1, [pere] = 2, [mere] = 2 });
        }

        CompletedMatch(
            GameType.CricketTeam, four, winnerId: adrien,
            teamByPlayerId: new Dictionary<long, int> { [adrien] = 1, [pere] = 1, [laura] = 2, [mere] = 2 });

        Assert.Equal(2, StatsOf("Adrien").DuoPartners);
        Assert.Equal(3, StatsOf("Adrien").DuoGamesPlayed);
    }

    /// <summary>
    /// Le Killer duo est un Killer ET un duo : il doit compter dans les deux.
    ///
    /// Il ne comptait dans aucun des deux. Les clauses par mode listaient les
    /// modes à la main et le nouveau venu n'y figurait pas : la partie tombait
    /// dans le total général sans apparaître dans le moindre détail, si bien que
    /// le total ne correspondait plus à la somme de ses lignes. Un écart qui ne
    /// plante rien et qu'on ne remarque qu'en additionnant à la main.
    /// </summary>
    [Fact]
    public void Un_Killer_duo_compte_a_la_fois_comme_victoire_au_Killer_et_comme_victoire_en_duo()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        var pere = AddPlayer("Pere");
        var mere = AddPlayer("Mere");

        CompletedMatch(
            GameType.KillerCompetitiveTeam,
            [adrien, laura, pere, mere],
            winnerId: adrien,
            finalRanks: new Dictionary<long, int> { [adrien] = 1, [laura] = 1, [pere] = 2, [mere] = 2 },
            teamByPlayerId: new Dictionary<long, int> { [adrien] = 1, [laura] = 1, [pere] = 2, [mere] = 2 },
            killerOutcomes: new Dictionary<long, KillerBilan>
            {
                [adrien] = new(Eliminations: 2, WasEliminated: false),
                [pere] = new(Eliminations: 0, WasEliminated: true),
            });

        var adrienStats = StatsOf("Adrien");
        Assert.Equal(1, adrienStats.GamesPlayed);
        Assert.Equal(1, adrienStats.TotalWins);
        Assert.Equal(1, adrienStats.KillerWins);
        Assert.Equal(1, adrienStats.DuoWins);
        Assert.Equal(1, adrienStats.DuoGamesPlayed);
        // Laura est sa coéquipière.
        Assert.Equal(1, adrienStats.DuoPartners);
        Assert.Equal(2, adrienStats.KillerEliminations);

        // Le coéquipier gagne aussi, et le perdant compte sa partie en duo.
        Assert.Equal(1, StatsOf("Laura").KillerWins);
        Assert.Equal(1, StatsOf("Pere").DuoGamesPlayed);
        Assert.Equal(1, StatsOf("Pere").KillerTimesEliminated);
    }

    /// <summary>
    /// Le détail par mode doit rendre le total.
    ///
    /// C'est la seule vérification qui attrape un mode oublié dans une clause :
    /// chaque victoire tombe dans exactement un des trois jeux, et un mode qui
    /// manque quelque part creuse l'écart sans rien casser d'autre.
    /// </summary>
    [Fact]
    public void Chaque_victoire_tombe_dans_exactement_un_mode_de_jeu()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        long[] duo = [adrien, laura, AddPlayer("Pere"), AddPlayer("Mere")];
        var teams = new Dictionary<long, int> { [duo[0]] = 1, [duo[1]] = 1, [duo[2]] = 2, [duo[3]] = 2 };

        CompletedMatch(GameType.X01_301, [adrien, laura], winnerId: adrien);
        CompletedMatch(GameType.X01_501, [adrien, laura], winnerId: adrien);
        CompletedMatch(GameType.Cricket, [adrien, laura], winnerId: adrien);
        CompletedMatch(GameType.Killer, [adrien, laura], winnerId: adrien);
        CompletedMatch(GameType.KillerCompetitive, [adrien, laura], winnerId: adrien);
        CompletedMatch(GameType.X01Team, duo, winnerId: adrien, teamByPlayerId: teams);
        CompletedMatch(GameType.CricketTeam, duo, winnerId: adrien, teamByPlayerId: teams);
        CompletedMatch(GameType.KillerCompetitiveTeam, duo, winnerId: adrien, teamByPlayerId: teams);

        var stats = StatsOf("Adrien");
        Assert.Equal(8, stats.GamesPlayed);
        Assert.Equal(8, stats.TotalWins);
        // Chaque victoire doit tomber dans un mode et un seul.
        Assert.Equal(stats.TotalWins, stats.X01Wins + stats.CricketWins + stats.KillerWins);
        // Le duo est un axe transverse : il recoupe les trois jeux.
        Assert.Equal(3, stats.DuoWins);
        Assert.Equal(3, stats.DuoGamesPlayed);
    }

    [Fact]
    public void Une_partie_en_solo_n_ajoute_aucune_statistique_de_duo()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");

        CompletedMatch(GameType.X01_301, [adrien, laura], winnerId: adrien);

        var stats = StatsOf("Adrien");
        Assert.Equal(0, stats.DuoGamesPlayed);
        Assert.Equal(0, stats.DuoPartners);
        Assert.Equal(0f, stats.DuoWinRatio, 0.001f);
    }

    [Fact]
    public void Supprimer_une_partie_emporte_ses_statistiques()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CompletedMatch(GameType.X01_301, [adrien], winnerId: adrien);
        PlayTurn(matchId, adrien, 1, [(20, 3), (20, 3), (20, 3)]);

        Assert.Equal(1, StatsOf("Adrien").GamesPlayed);

        DeleteMatch(matchId);

        var stats = StatsOf("Adrien");
        Assert.Equal(0, stats.GamesPlayed);
        Assert.Equal(0, stats.X01TotalThrows);
    }

    // ------------------------------------------- CHIFFRES, RECORDS, PRÉCISION

    [Fact]
    public void Le_chiffre_favori_est_le_plus_lance_tous_jeux_confondus()
    {
        var adrien = AddPlayer("Adrien");

        var x01 = CompletedMatch(GameType.X01_301, [adrien], winnerId: adrien);
        PlayTurn(x01, adrien, 1, [(20, 3), (20, 1), (19, 3)]);

        // Le Cricket compte dans le même palmarès : c'est la main du joueur
        // qu'on regarde, et elle ne change pas d'un jeu à l'autre.
        var cricket = CompletedMatch(GameType.Cricket, [adrien], winnerId: adrien);
        PlayTurn(cricket, adrien, 1, [(19, 1), (19, 1), (0, 1)]);

        var stats = StatsOf("Adrien");
        Assert.Equal(19, stats.FavoriteNumber);
        Assert.Equal(3, stats.FavoriteNumberHits);
        // Les six fléchettes lancées, le raté compris : c'est un compteur de
        // fléchettes, pas de réussites.
        Assert.Equal(6, stats.TotalDarts);
        // 3 fléchettes sur 6 parties sur le 19.
        Assert.Equal(50f, stats.FavoriteNumberRatio, 0.001f);
    }

    [Fact]
    public void La_liste_des_chiffres_garde_chaque_chiffre_le_plus_lance_d_abord()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CompletedMatch(GameType.X01_301, [adrien], winnerId: adrien);
        PlayTurn(matchId, adrien, 1, [(20, 1), (20, 1), (5, 1)]);
        PlayTurn(matchId, adrien, 2, [(1, 1), (0, 1), (0, 1)]);

        var top = Dao.GetNumberHits().Where(it => it.PlayerId == adrien);

        // Les ratés (0) n'y sont pas : « rien » n'est pas un chiffre du plateau.
        Assert.Equal([(20, 2), (5, 1), (1, 1)], top.Select(it => (it.BaseValue, it.Hits)));
    }

    [Fact]
    public void Les_grosses_volees_sont_comptees_sur_ce_qui_a_reellement_ete_encaisse()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CompletedMatch(GameType.X01_501, [adrien], winnerId: adrien);

        PlayTurn(matchId, adrien, 1, [(20, 3), (20, 3), (20, 3)]); // 180
        PlayTurn(matchId, adrien, 2, [(20, 3), (20, 3), (20, 1)]); // 140
        PlayTurn(matchId, adrien, 3, [(20, 3), (20, 2), (0, 1)]);  // 100
        PlayTurn(matchId, adrien, 4, [(20, 1), (5, 1), (1, 1)]);   // 26
        // Une volée bustée n'a rien retiré au score : elle ne compte nulle part.
        PlayTurn(matchId, adrien, 5, [(20, 3), (20, 3), (20, 3)], isBust: true);

        var stats = StatsOf("Adrien");
        Assert.Equal(1, stats.X01Turns180);
        Assert.Equal(2, stats.X01Turns140Plus);
        Assert.Equal(3, stats.X01Turns100Plus);
        // Neuf triples 20 lancés (3 + 2 + 1 dans les volées valides, 3 dans la
        // bustée) : le décompte des triples décrit le lancer, pas le score.
        Assert.Equal(9, stats.X01TripleTwenty);
    }

    [Fact]
    public void Le_meilleur_checkout_est_la_volee_qui_a_fini_une_partie_reellement_gagnee()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");

        var won = CompletedMatch(GameType.X01_301, [adrien, laura], winnerId: adrien);
        // Une grosse volée en cours de partie ne finit rien : elle ne peut pas
        // être un checkout, même si elle vaut plus que la dernière.
        PlayTurn(won, adrien, 1, [(20, 3), (20, 3), (20, 1)]);
        PlayTurn(won, adrien, 2, [(20, 2), (0, 1), (0, 1)]);

        // La dernière volée d'une partie perdue n'a rien fini non plus.
        var lost = CompletedMatch(GameType.X01_301, [adrien, laura], winnerId: laura);
        PlayTurn(lost, adrien, 1, [(20, 3), (20, 3), (20, 3)]);

        Assert.Equal(40, StatsOf("Adrien").X01BestCheckout);
        Assert.Equal(0, StatsOf("Laura").X01BestCheckout);
    }

    [Fact]
    public void La_victoire_la_plus_rapide_compte_les_flechettes_de_la_plus_courte_partie_gagnee()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");

        var longue = CompletedMatch(GameType.X01_301, [adrien, laura], winnerId: adrien);
        PlayTurn(longue, adrien, 1, [(20, 3), (20, 3), (20, 3)]);
        PlayTurn(longue, adrien, 2, [(20, 3), (20, 3), (20, 3)]);

        var courte = CompletedMatch(GameType.X01_301, [adrien, laura], winnerId: adrien);
        PlayTurn(courte, adrien, 1, [(20, 3), (20, 3), (20, 3)]);

        // Une partie perdue en deux fléchettes ne bat pas le record : on ne
        // gagne pas en abandonnant tôt.
        var defaiteRapide = CompletedMatch(GameType.X01_301, [adrien, laura], winnerId: laura);
        PlayTurn(defaiteRapide, adrien, 1, [(20, 1), (20, 1)]);

        Assert.Equal(3, StatsOf("Adrien").X01FastestWinDarts);
        Assert.Equal(0, StatsOf("Laura").X01FastestWinDarts);
    }

    [Fact]
    public void La_serie_en_cours_s_arrete_a_la_derniere_defaite()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");
        long[] players = [adrien, laura];

        // Les dates sont posées à la main : deux parties créées dans la même
        // milliseconde se retrouveraient à égalité, et l'ordre des victoires,
        // donc la série, dépendrait de SQLite.
        EndAt(CompletedMatch(GameType.X01_301, players, winnerId: adrien), 1_000);
        EndAt(CompletedMatch(GameType.X01_301, players, winnerId: laura), 2_000);
        EndAt(CompletedMatch(GameType.Cricket, players, winnerId: adrien), 3_000);
        EndAt(CompletedMatch(GameType.Killer, players, winnerId: adrien), 4_000);

        // Deux victoires depuis la défaite, et non les trois du total.
        Assert.Equal(2, StatsOf("Adrien").CurrentWinStreak);
        Assert.Equal(3, StatsOf("Adrien").TotalWins);
        // Laura n'a plus rien gagné depuis : sa série est retombée à zéro.
        Assert.Equal(0, StatsOf("Laura").CurrentWinStreak);
    }

    [Fact]
    public void Un_joueur_invaincu_a_toutes_ses_victoires_dans_sa_serie()
    {
        var adrien = AddPlayer("Adrien");
        long[] players = [adrien, AddPlayer("Laura")];

        EndAt(CompletedMatch(GameType.X01_301, players, winnerId: adrien), 1_000);
        EndAt(CompletedMatch(GameType.X01_301, players, winnerId: adrien), 2_000);

        Assert.Equal(2, StatsOf("Adrien").CurrentWinStreak);
    }

    [Fact]
    public void Les_touches_au_Killer_sont_reparties_entre_son_chiffre_et_ceux_des_autres()
    {
        var adrien = AddPlayer("Adrien");
        var laura = AddPlayer("Laura");

        var matchId = CompletedMatch(GameType.KillerCompetitive, [adrien, laura], winnerId: adrien);
        SetKillerTargetNumber(matchId, adrien, 7);
        SetKillerTargetNumber(matchId, laura, 11);

        // Son chiffre, celui de Laura, puis une fléchette dans un chiffre que
        // personne ne joue : elle n'a servi à rien et ne compte nulle part.
        PlayTurn(matchId, adrien, 1, [(7, 1), (11, 2), (3, 1)]);

        var stats = StatsOf("Adrien");
        Assert.Equal(1, stats.KillerOwnHits);
        Assert.Equal(1, stats.KillerHitsOnOpponents);
        Assert.Equal(2, stats.KillerUsefulThrows);
        Assert.Equal(3, stats.KillerTotalThrows);
        // Deux fléchettes utiles sur trois lancées.
        Assert.Equal(66.6f, stats.KillerAccuracy, 0.1f);
    }

    [Fact]
    public void La_cible_fetiche_du_Cricket_ignore_les_chiffres_que_le_Cricket_n_utilise_pas()
    {
        var adrien = AddPlayer("Adrien");
        var matchId = CompletedMatch(GameType.Cricket, [adrien], winnerId: adrien);

        // Le 7 est le plus lancé, mais il n'est pas une cible du Cricket : la
        // cible fétiche est le 17, le plus touché parmi celles qui comptent.
        PlayTurn(matchId, adrien, 1, [(7, 1), (7, 1), (7, 1)]);
        PlayTurn(matchId, adrien, 2, [(17, 1), (17, 1), (15, 1)]);
        PlayTurn(matchId, adrien, 3, [(25, 2), (0, 1), (0, 1)]);

        var stats = StatsOf("Adrien");
        Assert.Equal(17, stats.CricketFavoriteTarget);
        Assert.Equal(2, stats.CricketFavoriteTargetHits);
        Assert.Equal(1, stats.BullHits);
        Assert.Equal(1, stats.DoubleBullHits);
        // 4 cibles touchées (17, 17, 15, bull) sur 9 fléchettes.
        Assert.Equal(4, stats.CricketUsefulHits);
        Assert.Equal(44.4f, stats.CricketAccuracy, 0.1f);
    }
}
