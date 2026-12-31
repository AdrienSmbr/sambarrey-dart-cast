using System.Globalization;

namespace SambarreyDart.Domain.Olympiad;

/// <summary>
/// Les dates de l'olympiade, écrites et lues en français.
///
/// Les noms de jours et de mois sont écrits ici plutôt que demandés à une culture :
/// le résultat est le même sur tous les appareils, y compris ceux dont les données
/// de localisation sont réduites, et il se teste sans dépendre de la machine.
/// Toutes les dates sont des millisecondes depuis l'époque Unix, lues dans le fuseau
/// de l'appareil (ou celui passé en argument, pour les tests).
/// </summary>
public static class OlympiadDates
{
    /// <summary>Une journée en millisecondes, pour le bouton « Hier ».</summary>
    public const long OneDayMs = 24L * 60 * 60 * 1000;

    private static readonly string[] DayNames =
        ["dimanche", "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi"];

    private static readonly string[] MonthNames =
    [
        "janvier", "février", "mars", "avril", "mai", "juin",
        "juillet", "août", "septembre", "octobre", "novembre", "décembre",
    ];

    /// <summary>
    /// Date en toutes lettres : « samedi 15 août 2026 ».
    /// La télé se lit de loin, « 15/08 » y est illisible.
    /// </summary>
    public static string FormatDisplayDate(long epochMs, TimeZoneInfo? timeZone = null)
    {
        var date = ToLocal(epochMs, timeZone);
        return $"{DayNames[(int)date.DayOfWeek]} {Number(date.Day)} {MonthNames[date.Month - 1]} {Number(date.Year)}";
    }

    /// <summary>Jour et mois : « 15 août ».</summary>
    public static string FormatDayMonth(long epochMs, TimeZoneInfo? timeZone = null)
    {
        var date = ToLocal(epochMs, timeZone);
        return $"{Number(date.Day)} {MonthNames[date.Month - 1]}";
    }

    /// <summary>
    /// Le nom proposé par défaut à une nouvelle olympiade : « Olympiade du 15 août ».
    /// Il porte déjà la date du jour : c'est ce qu'on aurait tapé neuf fois sur dix,
    /// et il reste modifiable comme le reste.
    /// </summary>
    public static string SuggestedName(long todayMs, TimeZoneInfo? timeZone = null) =>
        $"Olympiade du {FormatDayMonth(todayMs, timeZone)}";

    /// <summary>Date courte du champ de saisie : « 15/08/2026 ».</summary>
    public static string FormatDay(long epochMs, TimeZoneInfo? timeZone = null) =>
        ToLocal(epochMs, timeZone).ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture);

    /// <summary>Date et heure d'une rencontre : « 15/08/2026 - 14:30 ».</summary>
    public static string FormatMatchDate(long epochMs, TimeZoneInfo? timeZone = null) =>
        ToLocal(epochMs, timeZone).ToString("dd'/'MM'/'yyyy' - 'HH':'mm", CultureInfo.InvariantCulture);

    /// <summary>
    /// Lit une date saisie à la main (« jj/mm/aaaa »), ou rend null si elle n'existe pas.
    ///
    /// La lecture est stricte : « 32/13/2026 » ne devient pas une date de février
    /// de l'année suivante sans broncher, sinon le champ accepterait n'importe quoi
    /// en silence.
    /// </summary>
    /// <returns>Minuit, heure locale, du jour saisi.</returns>
    public static long? ParseDay(string text, TimeZoneInfo? timeZone = null)
    {
        var trimmed = text.Trim();
        if (trimmed.Length != "jj/mm/aaaa".Length) return null;

        if (!DateTime.TryParseExact(
                trimmed,
                "dd'/'MM'/'yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var day))
        {
            return null;
        }

        var zone = timeZone ?? TimeZoneInfo.Local;
        var midnight = DateTime.SpecifyKind(day, DateTimeKind.Unspecified);
        return new DateTimeOffset(midnight, zone.GetUtcOffset(midnight)).ToUnixTimeMilliseconds();
    }

    private static DateTimeOffset ToLocal(long epochMs, TimeZoneInfo? timeZone) =>
        TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(epochMs), timeZone ?? TimeZoneInfo.Local);

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
