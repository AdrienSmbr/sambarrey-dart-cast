using System.Globalization;

namespace SambarreyDart.Presentation.Common;

/// <summary>
/// Dates affichées dans l'app, en français, à partir d'horodatages en millisecondes.
///
/// Les noms de mois sont écrits ici plutôt que demandés à la culture du système :
/// le texte reste le même sur tous les appareils, quelles que soient leur langue et les
/// données de localisation qu'ils embarquent.
/// </summary>
public static class FrenchDateFormat
{
    private static readonly string[] Months =
    [
        "janvier", "février", "mars", "avril", "mai", "juin",
        "juillet", "août", "septembre", "octobre", "novembre", "décembre",
    ];

    /// <summary>Carte de l'historique : « 17 août 2026 - 21:05 ».</summary>
    public static string HistoryCard(long epochMs, TimeZoneInfo? zone = null)
    {
        var d = ToLocal(epochMs, zone);
        return $"{Two(d.Day)} {Months[d.Month - 1]} {Year(d)} - {Time(d)}";
    }

    /// <summary>Date de l'ancien classement, sans l'année : « 17 août ».</summary>
    public static string DayMonth(long epochMs, TimeZoneInfo? zone = null)
    {
        var d = ToLocal(epochMs, zone);
        return $"{Number(d.Day)} {Months[d.Month - 1]}";
    }

    /// <summary>Séance d'entraînement : « 17/08 à 21:05 ».</summary>
    public static string SessionDate(long epochMs, TimeZoneInfo? zone = null)
    {
        var d = ToLocal(epochMs, zone);
        return $"{Two(d.Day)}/{Two(d.Month)} à {Time(d)}";
    }

    private static DateTime ToLocal(long epochMs, TimeZoneInfo? zone) =>
        TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(epochMs), zone ?? TimeZoneInfo.Local).DateTime;

    private static string Time(DateTime d) => $"{Two(d.Hour)}:{Two(d.Minute)}";

    private static string Two(int value) => value.ToString("00", CultureInfo.InvariantCulture);

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Year(DateTime d) => d.Year.ToString("0000", CultureInfo.InvariantCulture);
}
