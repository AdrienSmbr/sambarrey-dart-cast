namespace SambarreyDart.Cast;

/// <summary>État de la liaison avec l'écran distant.</summary>
public enum CastConnectionState
{
    /// <summary>Aucune télé : le cas normal, la partie se joue sans écran distant.</summary>
    Disconnected,

    /// <summary>Connexion en cours, ou reconnexion automatique après une coupure.</summary>
    Connecting,

    /// <summary>La page receiver tourne et le canal privé est ouvert : on peut envoyer.</summary>
    Connected,

    /// <summary>La connexion a échoué ou a été perdue sans pouvoir être rétablie.</summary>
    Error,
}
