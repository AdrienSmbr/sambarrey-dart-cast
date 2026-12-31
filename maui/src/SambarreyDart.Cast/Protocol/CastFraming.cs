using System.Buffers.Binary;

namespace SambarreyDart.Cast.Protocol;

/// <summary>
/// Mise en trame Cast v2 : chaque message protobuf est précédé de sa longueur sur
/// 4 octets, gros-boutiste.
/// </summary>
internal static class CastFraming
{
    /// <summary>Taille de l'en-tête de longueur.</summary>
    public const int HeaderSize = 4;

    /// <summary>
    /// Taille maximale du corps d'une trame. C'est la limite du Chromecast : au-delà
    /// il coupe la connexion.
    /// </summary>
    public const int MaxBodySize = 65536;

    /// <summary>Construit la trame complète (longueur + message) en un seul tampon.</summary>
    public static byte[] Frame(CastMessage message)
    {
        var size = CastMessageCodec.GetEncodedSize(message);
        if (size > MaxBodySize)
        {
            throw new CastProtocolException($"Message Cast trop grand : {size} octets (maximum {MaxBodySize}).");
        }

        var frame = new byte[HeaderSize + size];
        BinaryPrimitives.WriteUInt32BigEndian(frame, (uint)size);
        CastMessageCodec.Encode(message, frame.AsSpan(HeaderSize));
        return frame;
    }

    /// <summary>
    /// Écrit une trame d'un seul tenant : une écriture par message, pour qu'aucun
    /// autre envoi ne puisse s'intercaler entre l'en-tête et le corps.
    /// </summary>
    public static async Task WriteAsync(Stream stream, CastMessage message, CancellationToken cancellationToken)
    {
        var frame = Frame(message);
        await stream.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Lit la trame suivante. Renvoie <c>null</c> si le flux se termine proprement
    /// entre deux trames ; lève une exception s'il se termine au milieu d'une trame.
    /// </summary>
    public static async Task<CastMessage?> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        var header = new byte[HeaderSize];
        var read = await stream.ReadAtLeastAsync(header, HeaderSize, throwOnEndOfStream: false, cancellationToken)
            .ConfigureAwait(false);
        if (read == 0) return null;
        if (read < HeaderSize) throw new EndOfStreamException("Flux Cast coupé au milieu d'un en-tête.");

        var length = BinaryPrimitives.ReadUInt32BigEndian(header);
        if (length > MaxBodySize)
        {
            throw new CastProtocolException($"Trame Cast trop grande : {length} octets.");
        }

        var body = new byte[(int)length];
        await stream.ReadExactlyAsync(body, cancellationToken).ConfigureAwait(false);
        return CastMessageCodec.Decode(body);
    }
}
