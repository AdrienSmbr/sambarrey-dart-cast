namespace SambarreyDart.Cast.Protocol;

/// <summary>Trame ou message Cast illisible. Ne sort jamais du client : elle ferme la liaison.</summary>
internal sealed class CastProtocolException : Exception
{
    public CastProtocolException(string message) : base(message)
    {
    }
}
