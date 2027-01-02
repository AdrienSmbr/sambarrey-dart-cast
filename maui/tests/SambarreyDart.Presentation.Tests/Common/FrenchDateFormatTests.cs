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
    public void La_date_courte_ecrit_le_jour_sans_zero()
    {
        Assert.Equal("17 août", FrenchDateFormat.DayMonth(At(2026, 8, 17), Zone));
        Assert.Equal("1 décembre", FrenchDateFormat.DayMonth(At(2026, 12, 1), Zone));
    }

    [Fact]
    public void La_date_d_une_seance_est_tout_en_chiffres_et_suit_le_fuseau()
    {
        // 00:30 à +2, c'est encore 22:30 la veille en temps universel.
        var moment = At(2026, 8, 7, 0, 30);

        Assert.Equal("07/08 à 00:30", FrenchDateFormat.SessionDate(moment, Zone));
        Assert.Equal("06/08 à 22:30", FrenchDateFormat.SessionDate(moment, TimeZoneInfo.Utc));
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
}
