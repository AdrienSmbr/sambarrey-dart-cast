namespace SambarreyDart.Cast;

/// <summary>Que faire si la page receiver ne tourne pas encore sur l'appareil.</summary>
public enum CastLaunchPolicy
{
    /// <summary>
    /// Se rattacher à la session existante si notre application tourne déjà,
    /// la lancer sinon. C'est le comportement d'un appui sur le bouton Cast.
    /// </summary>
    LaunchOrJoin,

    /// <summary>
    /// Se rattacher uniquement : si notre application ne tourne pas, on ne touche
    /// pas à la télé. Sert au démarrage de l'app pour retrouver une partie en
    /// cours sans rallumer un écran que personne n'a demandé.
    /// </summary>
    JoinOnly,
}
