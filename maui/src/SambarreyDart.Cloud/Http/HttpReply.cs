namespace SambarreyDart.Cloud.Http;

/// <summary>
/// Issue d'un appel REST : soit le serveur a répondu (code + corps), soit il n'a pas été joint
/// (hors ligne, délai dépassé) et <see cref="Reached"/> est faux.
/// </summary>
internal readonly record struct HttpReply(bool Reached, int StatusCode, string Body, string? TransportError)
{
    public bool IsSuccess => Reached && StatusCode is >= 200 and < 300;

    public static HttpReply Unreachable(string error) => new(false, 0, string.Empty, error);
}
