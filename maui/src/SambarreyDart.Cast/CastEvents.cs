namespace SambarreyDart.Cast;

/// <summary>Changement d'état de la liaison.</summary>
public sealed class CastConnectionStateChangedEventArgs : EventArgs
{
    public CastConnectionStateChangedEventArgs(CastConnectionState oldState, CastConnectionState newState, string? error)
    {
        OldState = oldState;
        NewState = newState;
        Error = error;
    }

    public CastConnectionState OldState { get; }

    public CastConnectionState NewState { get; }

    /// <summary>Raison lisible quand le nouvel état est Erreur (ou Déconnecté par le récepteur), sinon <c>null</c>.</summary>
    public string? Error { get; }
}

/// <summary>La liaison est revenue toute seule après une coupure : l'app rejoue son dernier état.</summary>
public sealed class CastReconnectedEventArgs : EventArgs
{
    public CastReconnectedEventArgs(bool relaunched) => Relaunched = relaunched;

    /// <summary>
    /// <c>true</c> si la page receiver a dû être relancée (elle repart de l'écran
    /// d'attente), <c>false</c> si on a rejoint la session restée ouverte.
    /// </summary>
    public bool Relaunched { get; }
}

/// <summary>Message reçu de la page receiver sur un canal applicatif.</summary>
public sealed class CastMessageReceivedEventArgs : EventArgs
{
    public CastMessageReceivedEventArgs(string @namespace, string payload)
    {
        Namespace = @namespace;
        Payload = payload;
    }

    public string Namespace { get; }

    /// <summary>Contenu texte du message (du JSON pour la page receiver).</summary>
    public string Payload { get; }
}
