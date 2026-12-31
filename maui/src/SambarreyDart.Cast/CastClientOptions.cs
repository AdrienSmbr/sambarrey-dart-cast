namespace SambarreyDart.Cast;

/// <summary>Réglages du client Cast. Les valeurs par défaut conviennent à l'app ; les tests les raccourcissent.</summary>
public sealed class CastClientOptions
{
    /// <summary>Application receiver à lancer ou à rejoindre.</summary>
    public string ApplicationId { get; init; } = CastDefaults.ApplicationId;

    /// <summary>
    /// Canal dont on attend la déclaration par la page receiver après un lancement.
    ///
    /// Le Chromecast annonce l'application dès que la page commence à charger, mais
    /// la page n'écoute notre canal qu'une fois démarrée. Attendre que le canal
    /// figure dans l'état du receiver évite d'envoyer le premier instantané dans le
    /// vide. <c>null</c> pour ne rien attendre.
    /// </summary>
    public string? ReadyNamespace { get; init; } = CastDefaults.Namespace;

    /// <summary>Attente maximale de <see cref="ReadyNamespace"/> ; passé ce délai on continue quand même.</summary>
    public TimeSpan NamespaceReadyTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Délai maximal pour ouvrir la connexion TCP et terminer la poignée de main TLS.</summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Délai maximal de réponse à une requête simple (GET_STATUS).</summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Délai maximal de lancement de la page receiver (elle est téléchargée par le Chromecast).</summary>
    public TimeSpan LaunchTimeout { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>Attente maximale de l'accusé de réception du STOP à la déconnexion.</summary>
    public TimeSpan StopTimeout { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Période des PING envoyés à l'appareil.</summary>
    public TimeSpan HeartbeatInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Silence de l'appareil au-delà duquel la liaison est considérée comme coupée.</summary>
    public TimeSpan HeartbeatTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Retenter la connexion tout seul après une coupure réseau.</summary>
    public bool AutoReconnect { get; init; } = true;

    /// <summary>
    /// À la reconnexion, relancer la page receiver si elle ne tourne plus (Chromecast
    /// redémarré pendant la coupure). Sinon on se contente de rejoindre une session
    /// encore vivante.
    /// </summary>
    public bool RelaunchOnReconnect { get; init; } = true;

    /// <summary>Attente avant la première tentative de reconnexion ; elle double ensuite à chaque échec.</summary>
    public TimeSpan ReconnectInitialDelay { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>Plafond de l'attente entre deux tentatives de reconnexion.</summary>
    public TimeSpan ReconnectMaxDelay { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Durée au bout de laquelle on renonce à se reconnecter (état Erreur). <c>null</c> : jamais.</summary>
    public TimeSpan? ReconnectGiveUpAfter { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Nom annoncé à l'appareil dans le message CONNECT.</summary>
    public string UserAgent { get; init; } = "SambarreyDart";

    /// <summary>Journal de diagnostic facultatif. Ne doit pas lever d'exception (elles sont de toute façon avalées).</summary>
    public Action<string>? Logger { get; init; }

    /// <summary>Point d'accroche des tests : attendu juste avant chaque écriture d'un message applicatif.</summary>
    internal Func<Task>? BeforeSendHook { get; init; }
}
