namespace SambarreyDart.Cast.Protocol;

/// <summary>Application en cours d'exécution sur l'appareil, lue dans RECEIVER_STATUS.</summary>
internal sealed record ReceiverApplication(
    string AppId,
    string SessionId,
    string TransportId,
    string DisplayName,
    IReadOnlyList<string> Namespaces);

/// <summary>État de l'appareil : la liste des applications qui y tournent.</summary>
internal sealed record ReceiverStatus(IReadOnlyList<ReceiverApplication> Applications)
{
    public static ReceiverStatus Empty { get; } = new(Array.Empty<ReceiverApplication>());

    /// <summary>Notre application si elle tourne, <c>null</c> sinon.</summary>
    public ReceiverApplication? FindApplication(string appId)
    {
        foreach (var application in Applications)
        {
            if (string.Equals(application.AppId, appId, StringComparison.OrdinalIgnoreCase)) return application;
        }

        return null;
    }

    /// <summary>La session donnée est-elle toujours ouverte sur l'appareil ?</summary>
    public bool HasSession(string sessionId)
    {
        foreach (var application in Applications)
        {
            if (string.Equals(application.SessionId, sessionId, StringComparison.Ordinal)) return true;
        }

        return false;
    }
}

/// <summary>Message reçu sur un canal de contrôle, réduit à ce que le client en lit.</summary>
internal sealed record ControlMessage(string Type, int? RequestId, ReceiverStatus? Status, string? Reason);
