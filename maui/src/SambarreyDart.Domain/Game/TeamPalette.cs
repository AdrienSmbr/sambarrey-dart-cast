namespace SambarreyDart.Domain.Game;

/// <summary>
/// Couleur et nom d'une équipe, en duo comme en trio.
///
/// En équipe c'est l'équipe qui joue, pas ses membres : le bandeau du lanceur,
/// sa carte et la télé lui doivent donc une identité visuelle à elle. Prendre la
/// couleur d'un de ses joueurs reviendrait à désigner un capitaine que le jeu ne
/// connaît pas, et la même couleur pour toutes les équipes ne dirait plus rien.
///
/// Le format est celui des avatars (<c>#AARRGGBB</c>), pour que ces couleurs se
/// substituent partout à une couleur de joueur sans conversion.
/// </summary>
public static class TeamPalette
{
    // Les mêmes que la composition d'équipes avant la partie : une équipe
    // change d'écran, pas de couleur.
    //
    // Quinze teintes pour quinze équipes possibles : la liste boucle, et
    // s'arrêter à quatre donnait la même couleur à l'équipe 1 et à l'équipe 5,
    // deux cartes voisines impossibles à distinguer d'un coup d'œil, ce qui
    // est justement ce qu'on demande à une couleur d'équipe. Les quatre
    // premières sont inchangées : les parties à deux ou quatre équipes
    // gardent l'aspect qu'on leur connaît.
    private static readonly string[] Colors =
    [
        "#FF1E88E5", // bleu
        "#FFE53935", // rouge
        "#FF43A047", // vert
        "#FFFB8C00", // orange
        "#FF8E24AA", // violet
        "#FF00ACC1", // cyan
        "#FFD81B60", // rose
        "#FF7CB342", // vert clair
        "#FF5E35B1", // indigo
        "#FFF4511E", // orange foncé
        "#FF00897B", // sarcelle
        "#FFC0CA33", // lime
        "#FF6D4C41", // brun
        "#FF3949AB", // bleu nuit
        "#FF757575", // gris
    ];

    /// <summary>Couleur de l'équipe <paramref name="teamNumber"/>, numérotée à partir de 1.</summary>
    public static string ColorOf(int teamNumber) => Colors[Math.Max(0, teamNumber - 1) % Colors.Length];

    public static string LabelOf(int teamNumber) => $"Équipe {teamNumber}";
}
