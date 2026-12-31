namespace SambarreyDart.Cast;

/// <summary>
/// Constantes de l'écran distant.
///
/// Le receiver est une page web enregistrée auprès de Google : c'est cet
/// identifiant qui dit au Chromecast quelle page charger.
/// </summary>
public static class CastDefaults
{
    /// <summary>Application ID délivré par la console Google Cast.</summary>
    public const string ApplicationId = "05B8B88B";

    /// <summary>Canal de messages privé de l'app, partagé avec la page receiver.</summary>
    public const string Namespace = "urn:x-cast:com.sambarrey.dart";

    /// <summary>Port du protocole Cast v2 sur un Chromecast (les groupes audio en utilisent d'autres).</summary>
    public const int Port = 8009;
}
