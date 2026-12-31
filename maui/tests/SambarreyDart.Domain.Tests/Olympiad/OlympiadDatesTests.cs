using SambarreyDart.Domain.Olympiad;

namespace SambarreyDart.Domain.Tests.Olympiad;

/// <summary>
/// Les dates de l'olympiade en français : celles de l'écran, du nom proposé et de la télé.
/// Tout est vérifié dans un fuseau fixé, pour ne pas dépendre de la machine de test.
/// </summary>
public class OlympiadDatesTests
{
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    /// <summary>Paris en été, sans dépendre de la base de fuseaux de la machine.</summary>
    private static readonly TimeZoneInfo PlusTwo =
        TimeZoneInfo.CreateCustomTimeZone("test+2", TimeSpan.FromHours(2), "test+2", "test+2");

    private static long Epoch(int year, int month, int day, int hour = 0, int minute = 0) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

    [Fact]
    public void La_date_s_écrit_en_toutes_lettres_jour_de_la_semaine_compris()
    {
        Assert.Equal("samedi 15 août 2026", OlympiadDates.FormatDisplayDate(Epoch(2026, 8, 15, 12), Utc));
        Assert.Equal("dimanche 1 février 2026", OlympiadDates.FormatDisplayDate(Epoch(2026, 2, 1, 12), Utc));
        Assert.Equal("jeudi 31 décembre 2026", OlympiadDates.FormatDisplayDate(Epoch(2026, 12, 31, 12), Utc));
    }

    [Theory]
    [InlineData(2026, 8, 10, "lundi 10 août 2026")]
    [InlineData(2026, 8, 11, "mardi 11 août 2026")]
    [InlineData(2026, 8, 12, "mercredi 12 août 2026")]
    [InlineData(2026, 8, 13, "jeudi 13 août 2026")]
    [InlineData(2026, 8, 14, "vendredi 14 août 2026")]
    [InlineData(2026, 8, 15, "samedi 15 août 2026")]
    [InlineData(2026, 8, 16, "dimanche 16 août 2026")]
    public void Chaque_jour_de_la_semaine_porte_son_nom(int year, int month, int day, string expected)
    {
        Assert.Equal(expected, OlympiadDates.FormatDisplayDate(Epoch(year, month, day, 12), Utc));
    }

    [Theory]
    [InlineData(1, "janvier")]
    [InlineData(2, "février")]
    [InlineData(3, "mars")]
    [InlineData(4, "avril")]
    [InlineData(5, "mai")]
    [InlineData(6, "juin")]
    [InlineData(7, "juillet")]
    [InlineData(8, "août")]
    [InlineData(9, "septembre")]
    [InlineData(10, "octobre")]
    [InlineData(11, "novembre")]
    [InlineData(12, "décembre")]
    public void Chaque_mois_porte_son_nom(int month, string expected)
    {
        Assert.Equal($"5 {expected}", OlympiadDates.FormatDayMonth(Epoch(2026, month, 5, 12), Utc));
    }

    [Fact]
    public void Le_nom_proposé_porte_la_date_du_jour()
    {
        Assert.Equal("Olympiade du 15 août", OlympiadDates.SuggestedName(Epoch(2026, 8, 15, 12), Utc));
        Assert.Equal("Olympiade du 1 mars", OlympiadDates.SuggestedName(Epoch(2026, 3, 1, 12), Utc));
    }

    [Fact]
    public void Le_jour_est_celui_du_fuseau_de_l_appareil_pas_celui_d_utc()
    {
        // 23 h UTC le 14 août : il est déjà 1 h du matin le 15 à Paris.
        var lateEvening = Epoch(2026, 8, 14, 23);

        Assert.Equal("vendredi 14 août 2026", OlympiadDates.FormatDisplayDate(lateEvening, Utc));
        Assert.Equal("samedi 15 août 2026", OlympiadDates.FormatDisplayDate(lateEvening, PlusTwo));
        Assert.Equal("15/08/2026", OlympiadDates.FormatDay(lateEvening, PlusTwo));
        Assert.Equal("15/08/2026 - 01:00", OlympiadDates.FormatMatchDate(lateEvening, PlusTwo));
    }

    [Fact]
    public void La_date_courte_garde_ses_zéros()
    {
        Assert.Equal("05/03/2026", OlympiadDates.FormatDay(Epoch(2026, 3, 5, 12), Utc));
        Assert.Equal("05/03/2026 - 09:07", OlympiadDates.FormatMatchDate(Epoch(2026, 3, 5, 9, 7), Utc));
    }

    [Fact]
    public void Une_date_saisie_se_lit_à_minuit_heure_locale()
    {
        Assert.Equal(Epoch(2026, 8, 15), OlympiadDates.ParseDay("15/08/2026", Utc));
        Assert.Equal(Epoch(2026, 8, 14, 22), OlympiadDates.ParseDay("15/08/2026", PlusTwo));
        Assert.Equal(Epoch(2026, 8, 15), OlympiadDates.ParseDay("  15/08/2026 ", Utc));
    }

    [Fact]
    public void Une_date_lue_puis_réécrite_redonne_la_saisie()
    {
        var parsed = OlympiadDates.ParseDay("29/02/2028", PlusTwo);

        Assert.NotNull(parsed);
        Assert.Equal("29/02/2028", OlympiadDates.FormatDay(parsed.Value, PlusTwo));
    }

    [Theory]
    [InlineData("")]
    [InlineData("15/08/26")]
    [InlineData("5/8/2026")]
    [InlineData("32/13/2026")]
    [InlineData("31/02/2026")]
    [InlineData("29/02/2026")]
    [InlineData("15-08-2026")]
    [InlineData("aa/bb/cccc")]
    [InlineData("15/08/20266")]
    public void Une_date_qui_n_existe_pas_est_refusée(string text)
    {
        Assert.Null(OlympiadDates.ParseDay(text, Utc));
    }

    [Fact]
    public void Hier_est_à_une_journée_d_aujourd_hui()
    {
        var today = Epoch(2026, 8, 15, 12);

        Assert.Equal("14/08/2026", OlympiadDates.FormatDay(today - OlympiadDates.OneDayMs, Utc));
    }
}
