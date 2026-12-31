using System.Globalization;
using SambarreyDart.Domain.Training;

namespace SambarreyDart.Domain.Olympiad;

/// <summary>Petites mises en forme partagées par l'écran de l'olympiade.</summary>
public static class OlympiadFormat
{
    private static readonly string[] TeamColorCycle =
    [
        "#FF2196F3", "#FFE53935", "#FF4CAF50", "#FFFF9800", "#FF9C27B0", "#FF00ACC1",
    ];

    /// <summary>Un score entier reste entier à l'affichage : « 21 », pas « 21,0 ».</summary>
    public static string FormatScore(double value)
    {
        // Même garde que l'app Android : la troncature en entier doit redonner la valeur.
        if (Math.Abs(value) < 1e18 && Math.Truncate(value) == value)
        {
            return ((long)value).ToString(CultureInfo.InvariantCulture);
        }

        return FrenchNumber.Format(value, 1);
    }

    /// <summary>Couleur proposée à une nouvelle équipe : on tourne dans la palette.</summary>
    /// <param name="teamCount">Nombre d'équipes déjà créées.</param>
    public static string DefaultTeamColor(int teamCount) => TeamColorCycle[teamCount % TeamColorCycle.Length];
}
