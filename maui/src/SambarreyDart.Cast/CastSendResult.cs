namespace SambarreyDart.Cast;

/// <summary>Issue d'un envoi. Aucune de ces issues n'est une exception : au pire, on n'a rien envoyé.</summary>
public enum CastSendResult
{
    /// <summary>Le message est parti vers la télé.</summary>
    Sent,

    /// <summary>Pas de télé connectée : rien n'a été envoyé.</summary>
    NotConnected,

    /// <summary>Un message plus récent du même canal l'a remplacé avant son départ.</summary>
    Superseded,

    /// <summary>Le message dépasse la taille maximale d'une trame Cast (64 Kio).</summary>
    TooLarge,

    /// <summary>L'écriture a échoué (coupure réseau en plein envoi) ou les arguments sont invalides.</summary>
    Failed,

    /// <summary>L'appelant a annulé l'attente. Le message peut tout de même partir.</summary>
    Cancelled,
}
