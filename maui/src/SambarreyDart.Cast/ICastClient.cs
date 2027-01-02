using SambarreyDart.Cast.Discovery;

namespace SambarreyDart.Cast;

/// <summary>
/// Liaison avec l'écran distant.
///
/// Volontairement tolérante : l'absence de Chromecast ou de réseau n'est pas une
/// erreur, c'est le cas normal. La partie doit rester parfaitement jouable sans
/// écran distant, donc tout échec se traduit par « on n'envoie rien », jamais par
/// une exception qui remonterait dans le jeu. Aucune méthode de cette interface ne
/// lève d'exception.
///
/// Les évènements sont levés hors du thread d'affichage, dans l'ordre où les
/// changements se sont produits.
/// </summary>
public interface ICastClient : IAsyncDisposable
{
    /// <summary>État courant de la liaison.</summary>
    CastConnectionState State { get; }

    /// <summary>Raccourci : <see cref="State"/> vaut <see cref="CastConnectionState.Connected"/>.</summary>
    bool IsConnected { get; }

    /// <summary>Appareil visé par la dernière connexion demandée, <c>null</c> si aucune.</summary>
    CastDevice? Device { get; }

    /// <summary>Raison du dernier échec, <c>null</c> si la liaison va bien.</summary>
    string? LastError { get; }

    /// <summary>Levé à chaque changement de <see cref="State"/>.</summary>
    event EventHandler<CastConnectionStateChangedEventArgs>? StateChanged;

    /// <summary>
    /// Levé après une reconnexion automatique réussie, juste après le passage à
    /// l'état Connecté. La télé arrive en cours de route : l'app lui renvoie tout
    /// de suite ce qu'elle devrait afficher.
    /// </summary>
    event EventHandler<CastReconnectedEventArgs>? Reconnected;

    /// <summary>Levé pour chaque message reçu de la page receiver sur un canal applicatif.</summary>
    event EventHandler<CastMessageReceivedEventArgs>? MessageReceived;

    /// <summary>
    /// Ouvre la liaison avec l'appareil, puis rejoint la page receiver si elle tourne
    /// déjà (revenir dans l'app en pleine partie ne recharge pas la page) ou la lance.
    /// </summary>
    /// <returns><c>true</c> si la télé est prête à recevoir des messages.</returns>
    Task<bool> ConnectAsync(
        CastDevice device,
        CastLaunchPolicy policy = CastLaunchPolicy.LaunchOrJoin,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Envoie un message texte JSON sur un canal applicatif.
    ///
    /// Les envois partent un par un, dans l'ordre des appels. Si plusieurs messages
    /// d'un même canal attendent, seul le dernier part : un état ancien ne peut
    /// jamais écraser un plus récent.
    /// </summary>
    Task<CastSendResult> SendAsync(string @namespace, string json, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ferme la liaison et arrête toute reconnexion automatique.
    /// </summary>
    /// <param name="stopReceiver">
    /// Éteindre la page sur la télé : sans ça elle resterait affichée avec le score
    /// figé d'une partie terminée.
    /// </param>
    Task DisconnectAsync(bool stopReceiver = true, CancellationToken cancellationToken = default);
}
