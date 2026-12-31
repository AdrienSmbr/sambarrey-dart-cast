using SambarreyDart.Presentation.Common;

namespace SambarreyDart.Presentation.Tests.Common;

public class FrenchDateFormatTests
{
    /// <summary>Fuseau fixe, pour que l'attendu ne dépende pas de la machine qui lance les tests.</summary>
    private static readonly TimeZoneInfo Zone =
        TimeZoneInfo.CreateCustomTimeZone("test+2", TimeSpan.FromHours(2), "test+2", "test+2");

    private static long At(int year, int month, int day, int hour = 0, int minute = 0) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.FromHours(2)).ToUnixTimeMilliseconds();

    [Fact]
    public void La_carte_de_l_historique_ecrit_le_jour_sur_deux_chiffres_et_le_mois_en_lettres()
    {
        Assert.Equal("17 août 2026 - 21:05", FrenchDateFormat.HistoryCard(At(2026, 8, 17, 21, 5), Zone));
        Assert.Equal("05 mars 2026 - 08:03", FrenchDateFormat.HistoryCard(At(2026, 3, 5, 8, 3), Zone));
    }

    [Fact]
    public void Le_detail_d_une_partie_separe_la_date_et_l_heure_par_une_puce()
    {
        Assert.Equal("17 août 2026  •  21:05", FrenchDateFormat.HistoryDetail(At(2026, 8, 17, 21, 5), Zone));
    }

    [Fact]
    public void La_date_d_une_olympiade_s_ecrit_en_toutes_lettres()
    {
        Assert.Equal("lundi 17 août 2026", FrenchDateFormat.LongDay(At(2026, 8, 17, 21, 5), Zone));
        // Le jour n'est pas complété par un zéro ici.
        Assert.Equal("jeudi 5 mars 2026", FrenchDateFormat.LongDay(At(2026, 3, 5), Zone));
    }

    [Fact]
    public void Le_nom_propose_pour_une_olympiade_reprend_le_jour_et_le_mois()
    {
        Assert.Equal("17 août", FrenchDateFormat.DayMonth(At(2026, 8, 17), Zone));
        Assert.Equal("1 décembre", FrenchDateFormat.DayMonth(At(2026, 12, 1), Zone));
    }

    [Fact]
    public void Les_formats_courts_sont_tout_en_chiffres()
    {
        var moment = At(2026, 8, 7, 9, 5);

        Assert.Equal("07/08/2026 - 09:05", FrenchDateFormat.MatchDate(moment, Zone));
        Assert.Equal("07/08 à 09:05", FrenchDateFormat.SessionDate(moment, Zone));
        Assert.Equal("07/08/2026", FrenchDateFormat.Day(moment, Zone));
    }

    [Fact]
    public void Les_douze_mois_sont_en_francais()
    {
        string[] expected =
        [
            "janvier", "février", "mars", "avril", "mai", "juin",
            "juillet", "août", "septembre", "octobre", "novembre", "décembre",
        ];

        for (var month = 1; month <= 12; month++)
        {
            Assert.Equal($"15 {expected[month - 1]}", FrenchDateFormat.DayMonth(At(2026, month, 15), Zone));
        }
    }

    [Fact]
    public void Les_sept_jours_sont_en_francais()
    {
        // Du lundi 17 au dimanche 23 août 2026.
        string[] expected = ["lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi", "dimanche"];

        for (var i = 0; i < 7; i++)
        {
            Assert.Equal(
                $"{expected[i]} {17 + i} août 2026",
                FrenchDateFormat.LongDay(At(2026, 8, 17 + i, 12), Zone));
        }
    }

    [Fact]
    public void L_heure_affichee_suit_le_fuseau_demande()
    {
        // 00:30 à +2, c'est encore 22:30 la veille en temps universel.
        var moment = At(2026, 8, 17, 0, 30);

        Assert.Equal("17/08/2026 - 00:30", FrenchDateFormat.MatchDate(moment, Zone));
        Assert.Equal("16/08/2026 - 22:30", FrenchDateFormat.MatchDate(moment, TimeZoneInfo.Utc));
    }

    [Fact]
    public void Une_date_saisie_a_la_main_donne_minuit_ce_jour_la()
    {
        Assert.Equal(At(2026, 8, 17), FrenchDateFormat.ParseDay("17/08/2026", Zone));
        Assert.Equal(At(2026, 8, 17), FrenchDateFormat.ParseDay("  17/08/2026 ", Zone));
        // Année bissextile.
        Assert.Equal(At(2028, 2, 29), FrenchDateFormat.ParseDay("29/02/2028", Zone));
    }

    [Fact]
    public void La_saisie_et_l_affichage_d_un_jour_sont_inverses()
    {
        var parsed = FrenchDateFormat.ParseDay("03/01/2027", Zone);

        Assert.NotNull(parsed);
        Assert.Equal("03/01/2027", FrenchDateFormat.Day(parsed.Value, Zone));
    }

    [Theory]
    [InlineData("32/13/2026")] // n'existe pas : ne devient pas une date de l'année suivante
    [InlineData("29/02/2026")] // 2026 n'est pas bissextile
    [InlineData("31/04/2026")]
    [InlineData("00/08/2026")]
    [InlineData("17/00/2026")]
    [InlineData("1/8/2026")] // trop court : le champ attend jj/mm/aaaa
    [InlineData("17-08-2026")]
    [InlineData("17/08/26")]
    [InlineData("aa/bb/cccc")]
    [InlineData("17/08/20x6")]
    [InlineData("17/8/20266")]
    [InlineData("")]
    [InlineData(null)]
    public void Une_date_qui_n_existe_pas_est_refusee(string? text)
    {
        Assert.Null(FrenchDateFormat.ParseDay(text, Zone));
    }

    [Fact]
    public void Sans_fuseau_precise_c_est_celui_de_l_appareil()
    {
        var parsed = FrenchDateFormat.ParseDay("17/08/2026");

        Assert.NotNull(parsed);
        Assert.Equal("17/08/2026", FrenchDateFormat.Day(parsed.Value));
        Assert.Equal("17/08/2026 - 00:00", FrenchDateFormat.MatchDate(parsed.Value));
    }
}
