using System.Globalization;

namespace SambarreyDart.Presentation.Common;

/// <summary>
/// Dates affichées dans l'app, en français, à partir d'horodatages en millisecondes.
///
/// Les noms de mois et de jours sont écrits ici plutôt que demandés à la culture du système :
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

    /// <summary>Indexé par <see cref="DayOfWeek"/> : dimanche en premier.</summary>
    private static readonly string[] Days =
    [
        "dimanche", "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi",
    ];

    /// <summary>Carte de l'historique : « 17 août 2026 - 21:05 ».</summary>
    public static string HistoryCard(long epochMs, TimeZoneInfo? zone = null)
    {
        var d = ToLocal(epochMs, zone);
        return $"{Two(d.Day)} {Months[d.Month - 1]} {Year(d)} - {Time(d)}";
    }

    /// <summary>Détail d'une partie : « 17 août 2026  •  21:05 ».</summary>
    public static string HistoryDetail(long epochMs, TimeZoneInfo? zone = null)
    {
        var d = ToLocal(epochMs, zone);
        return $"{Two(d.Day)} {Months[d.Month - 1]} {Year(d)}  •  {Time(d)}";
    }

    /// <summary>Date d'une olympiade, en toutes lettres : « lundi 17 août 2026 ».</summary>
    public static string LongDay(long epochMs, TimeZoneInfo? zone = null)
    {
        var d = ToLocal(epochMs, zone);
        return $"{Days[(int)d.DayOfWeek]} {Number(d.Day)} {Months[d.Month - 1]} {Year(d)}";
    }

    /// <summary>Ce qui compose le nom proposé par défaut : « Olympiade du 17 août ».</summary>
    public static string DayMonth(long epochMs, TimeZoneInfo? zone = null)
    {
        var d = ToLocal(epochMs, zone);
        return $"{Number(d.Day)} {Months[d.Month - 1]}";
    }

    /// <summary>Partie proposée à une épreuve d'olympiade : « 17/08/2026 - 21:05 ».</summary>
    public static string MatchDate(long epochMs, TimeZoneInfo? zone = null)
    {
        var d = ToLocal(epochMs, zone);
        return $"{Two(d.Day)}/{Two(d.Month)}/{Year(d)} - {Time(d)}";
    }

    /// <summary>Séance d'entraînement : « 17/08 à 21:05 ».</summary>
    public static string SessionDate(long epochMs, TimeZoneInfo? zone = null)
    {
        var d = ToLocal(epochMs, zone);
        return $"{Two(d.Day)}/{Two(d.Month)} à {Time(d)}";
    }

    /// <summary>Jour saisi à la main : « 17/08/2026 ». L'inverse de <see cref="ParseDay"/>.</summary>
    public static string Day(long epochMs, TimeZoneInfo? zone = null)
    {
        var d = ToLocal(epochMs, zone);
        return $"{Two(d.Day)}/{Two(d.Month)}/{Year(d)}";
    }

    /// <summary>
    /// Lit une date saisie à la main (jj/mm/aaaa), ou rend null si elle n'existe pas.
    ///
    /// La lecture est stricte : « 32/13/2026 » ne devient pas une date de février de
    /// l'année suivante, sinon le champ accepterait n'importe quoi en silence.
    /// </summary>
    /// <returns>Minuit, heure locale, du jour saisi.</returns>
    public static long? ParseDay(string? text, TimeZoneInfo? zone = null)
    {
        var trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length != "jj/mm/aaaa".Length)
        {
            return null;
        }

        var parts = trimmed.Split('/');
        if (parts.Length != 3
            || !TryDigits(parts[0], out var day)
            || !TryDigits(parts[1], out var month)
            || !TryDigits(parts[2], out var year))
        {
            return null;
        }

        if (year is < 1 or > 9999 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            return null;
        }

        var local = new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Unspecified);
        var tz = zone ?? TimeZoneInfo.Local;
        if (tz.IsInvalidTime(local))
        {
            // Minuit n'existe pas ce jour-là (changement d'heure) : le jour commence une heure plus tard.
            local = local.AddHours(1);
        }

        var utc = TimeZoneInfo.ConvertTimeToUtc(local, tz);
        return new DateTimeOffset(utc, TimeSpan.Zero).ToUnixTimeMilliseconds();
    }

    private static bool TryDigits(string part, out int value)
    {
        value = 0;
        if (part.Length == 0)
        {
            return false;
        }

        foreach (var c in part)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }
        }

        return int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private static DateTime ToLocal(long epochMs, TimeZoneInfo? zone) =>
        TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(epochMs), zone ?? TimeZoneInfo.Local).DateTime;

    private static string Time(DateTime d) => $"{Two(d.Hour)}:{Two(d.Minute)}";

    private static string Two(int value) => value.ToString("00", CultureInfo.InvariantCulture);

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Year(DateTime d) => d.Year.ToString("0000", CultureInfo.InvariantCulture);
}
