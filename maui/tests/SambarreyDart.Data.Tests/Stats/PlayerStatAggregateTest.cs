using SambarreyDart.Data.Stats;

namespace SambarreyDart.Data.Tests.Stats;

/// <summary>Les valeurs dérivées de l'agrégat : moyennes, ratios et totaux calculés hors de la base.</summary>
public class PlayerStatAggregateTest
{
    [Fact]
    public void Sans_aucune_partie_toutes_les_valeurs_derivees_valent_zero()
    {
        var stats = new PlayerStatAggregate();

        Assert.Equal(0f, stats.WinRatio);
        Assert.Equal(0f, stats.X01PPD);
        Assert.Equal(0f, stats.X01PPR);
        Assert.Equal(0f, stats.X01ZeroRatio);
        Assert.Equal(0f, stats.KillerEliminationRatio);
        Assert.Equal(0f, stats.CricketEmptyTurnRatio);
        Assert.Equal(0f, stats.KillerEmptyTurnRatio);
        Assert.Equal(0f, stats.DuoWinRatio);
        Assert.Equal(0f, stats.FavoriteNumberRatio);
        Assert.Equal(0f, stats.KillerAccuracy);
        Assert.Equal(0f, stats.CricketAccuracy);
        Assert.Equal(0, stats.TotalEmptyTurns);
        Assert.Equal(0, stats.PodiumFinishes);
        Assert.Equal(0, stats.PodiumPoints);
        Assert.Equal(0, stats.KillerUsefulThrows);
    }

    [Fact]
    public void Les_volees_a_vide_s_additionnent_tous_modes_confondus()
    {
        var stats = new PlayerStatAggregate { X01EmptyTurns = 2, CricketEmptyTurns = 3, KillerEmptyTurns = 4 };

        Assert.Equal(9, stats.TotalEmptyTurns);
    }

    [Fact]
    public void Le_podium_compte_les_places_et_pondere_les_points()
    {
        var stats = new PlayerStatAggregate { FirstPlaces = 2, SecondPlaces = 3, ThirdPlaces = 4 };

        Assert.Equal(9, stats.PodiumFinishes);
        Assert.Equal(2 * 3 + 3 * 2 + 4, stats.PodiumPoints);
    }

    /// <summary>Le nombre de volées est le nombre de fléchettes divisé par trois, sans le reste.</summary>
    [Fact]
    public void Le_ratio_de_volees_a_vide_se_rapporte_aux_volees_entieres()
    {
        var cricket = new PlayerStatAggregate { CricketTotalHits = 8, CricketEmptyTurns = 1 };
        var killer = new PlayerStatAggregate { KillerTotalThrows = 14, KillerEmptyTurns = 1 };

        // 8 fléchettes = 2 volées entières ; 14 fléchettes = 4 volées entières.
        Assert.Equal(50f, cricket.CricketEmptyTurnRatio, 0.001f);
        Assert.Equal(25f, killer.KillerEmptyTurnRatio, 0.001f);
    }

    [Fact]
    public void Moins_de_trois_flechettes_ne_font_pas_une_volee()
    {
        var stats = new PlayerStatAggregate { CricketTotalHits = 2, KillerTotalThrows = 2 };

        Assert.Equal(0f, stats.CricketEmptyTurnRatio);
        Assert.Equal(0f, stats.KillerEmptyTurnRatio);
    }

    [Fact]
    public void Le_ratio_d_eliminations_vaut_les_eliminations_tant_qu_on_n_est_jamais_sorti()
    {
        Assert.Equal(4f, new PlayerStatAggregate { KillerEliminations = 4 }.KillerEliminationRatio);
        Assert.Equal(
            2f,
            new PlayerStatAggregate { KillerEliminations = 4, KillerTimesEliminated = 2 }.KillerEliminationRatio);
    }

    [Fact]
    public void Les_precisions_sont_des_pourcentages_des_flechettes_lancees()
    {
        var stats = new PlayerStatAggregate
        {
            KillerTotalThrows = 8,
            KillerOwnHits = 1,
            KillerHitsOnOpponents = 1,
            CricketTotalHits = 10,
            CricketUsefulHits = 4,
            TotalDarts = 40,
            FavoriteNumberHits = 10,
            DuoGamesPlayed = 5,
            DuoWins = 2,
        };

        Assert.Equal(2, stats.KillerUsefulThrows);
        Assert.Equal(25f, stats.KillerAccuracy, 0.001f);
        Assert.Equal(40f, stats.CricketAccuracy, 0.001f);
        Assert.Equal(25f, stats.FavoriteNumberRatio, 0.001f);
        Assert.Equal(40f, stats.DuoWinRatio, 0.001f);
    }
}
