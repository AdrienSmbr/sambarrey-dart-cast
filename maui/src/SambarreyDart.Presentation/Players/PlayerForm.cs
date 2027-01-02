using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Presentation.Players;

/// <summary>Couleurs proposées pour l'avatar, rangées par teinte.</summary>
public static class AvatarColors
{
    /// <summary>
    /// Une fiche existante porte son code couleur en base : retirer une teinte d'ici laisserait des
    /// joueurs avec une couleur qu'aucune pastille du sélecteur ne montre comme choisie.
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
    [
        // Rouges et oranges
        "#FFE53935", "#FFFF7043", "#FFFF9800", "#FFFFB300",
        // Jaunes et verts
        "#FFFDD835", "#FFC0CA33", "#FF7CB342", "#FF4CAF50",
        // Turquoises et cyans
        "#FF26A69A", "#FF03DAC5", "#FF00ACC1", "#FF29B6F6",
        // Bleus et indigos
        "#FF2196F3", "#FF3F51B5", "#FF5C6BC0", "#FF6200EE",
        // Violets et roses
        "#FF7E57C2", "#FF9C27B0", "#FFBB86FC", "#FFD500F9",
        "#FFE91E63", "#FFEC407A",
        // Neutres chauds et froids
        "#FF8D6E63", "#FF78909C",
    ];
}

/// <summary>Mise en forme des noms saisis.</summary>
public static class PlayerNaming
{
    /// <summary>
    /// Met une majuscule à chaque partie du prénom, quelle que soit la saisie, prénoms composés compris :
    /// « jean-marc » devient « Jean-Marc ». Après une apostrophe, la majuscule tapée est gardée : « L'Été ».
    /// </summary>
    public static string Capitalize(string name)
    {
        var typed = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var letters = typed.ToLowerInvariant().ToCharArray();
        for (var i = 0; i < letters.Length; i++)
        {
            if (i == 0 || letters[i - 1] is ' ' or '-') letters[i] = char.ToUpperInvariant(letters[i]);
            else if (letters[i - 1] is '\'' or '’') letters[i] = typed[i];
        }
        return new string(letters);
    }
}

/// <summary>Une fiche en cours de saisie, nouvelle ou existante.</summary>
public sealed class PlayerForm(PlayerEntity? player = null)
{
    /// <summary>La fiche modifiée ; <c>null</c> pour une création.</summary>
    public PlayerEntity? Existing { get; } = player;

    public string Title => Existing is null ? "Ajouter un joueur" : "Modifier le joueur";

    public string Name { get; set; } = player?.Name ?? "";

    public string ColorHex { get; set; } = player?.AvatarColorHex ?? AvatarColors.All[0];

    public string Announcement { get; set; } = player?.TurnAnnouncement ?? "";

    public bool CanSave => !string.IsNullOrWhiteSpace(Name);

    /// <summary>La phrase à enregistrer : vide, c'est la phrase par défaut.</summary>
    public string? SavedAnnouncement => string.IsNullOrWhiteSpace(Announcement) ? null : Announcement.Trim();

    public bool IsColor(string hex) => string.Equals(hex, ColorHex, StringComparison.OrdinalIgnoreCase);
}
