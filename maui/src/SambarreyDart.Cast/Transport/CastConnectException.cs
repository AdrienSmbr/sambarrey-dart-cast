namespace SambarreyDart.Cast.Transport;

/// <summary>Pourquoi l'ouverture d'une session a échoué.</summary>
internal enum CastConnectFailure
{
    /// <summary>L'appareil ne répond pas (éteint, autre réseau, mauvaise adresse).</summary>
    Unreachable,

    /// <summary>Rattachement seul demandé, et notre application ne tourne pas.</summary>
    ApplicationNotRunning,

    /// <summary>L'appareil a refusé de lancer l'application.</summary>
    LaunchFailed,

    /// <summary>L'appareil a répondu de travers ou trop tard.</summary>
    Protocol,
}

/// <summary>Échec d'ouverture de session. Ne sort jamais de <see cref="CastClient"/>.</summary>
internal sealed class CastConnectException : Exception
{
    public CastConnectException(CastConnectFailure failure, string message, Exception? inner = null)
        : base(message, inner)
    {
        Failure = failure;
    }

    public CastConnectFailure Failure { get; }
}
