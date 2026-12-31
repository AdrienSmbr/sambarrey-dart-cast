using System.Globalization;

namespace SambarreyDart.Domain.Training;

/// <summary>
/// Nombres décimaux tels que l'app Android les affichait sur une tablette en français :
/// virgule décimale, quel que soit le réglage de l'appareil.
///
/// Le format est écrit à la main plutôt que demandé à une culture : le résultat ne
/// dépend ni des données de localisation embarquées ni de la langue du système.
/// </summary>
internal static class FrenchNumber
{
    /// <summary>
    /// Équivalent de <c>"%.Nf".format(value)</c> en français.
    ///
    /// L'arrondi se fait au demi supérieur sur l'écriture décimale du nombre, comme
    /// en Java : 13,25 donne « 13,3 », là où le format « F1 » de .NET appliqué
    /// directement au double rend « 13,2 ».
    /// </summary>
    public static string Format(double value, int decimals)
    {
        var format = "F" + decimals.ToString(CultureInfo.InvariantCulture);

        // Hors de la plage d'un decimal (ou non fini) : il n'y a plus de décimales à arrondir.
        if (double.IsNaN(value) || Math.Abs(value) >= 1e15)
        {
            return value.ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');
        }

        var rounded = Math.Round((decimal)value, decimals, MidpointRounding.AwayFromZero);
        return rounded.ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');
    }
}
