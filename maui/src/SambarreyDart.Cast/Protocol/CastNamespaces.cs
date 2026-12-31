namespace SambarreyDart.Cast.Protocol;

/// <summary>Canaux et identifiants fixes du protocole Cast v2.</summary>
internal static class CastNamespaces
{
    /// <summary>Ouverture et fermeture des connexions virtuelles (CONNECT, CLOSE).</summary>
    public const string Connection = "urn:x-cast:com.google.cast.tp.connection";

    /// <summary>Battement de coeur (PING, PONG).</summary>
    public const string Heartbeat = "urn:x-cast:com.google.cast.tp.heartbeat";

    /// <summary>Pilotage de l'appareil (GET_STATUS, LAUNCH, STOP, RECEIVER_STATUS).</summary>
    public const string Receiver = "urn:x-cast:com.google.cast.receiver";

    /// <summary>Identifiant de l'émetteur sur la connexion.</summary>
    public const string SenderId = "sender-0";

    /// <summary>Identifiant de la plateforme du Chromecast, par opposition à une application lancée dessus.</summary>
    public const string PlatformId = "receiver-0";

    /// <summary>Destinataire des messages diffusés à tous les émetteurs.</summary>
    public const string Broadcast = "*";
}
