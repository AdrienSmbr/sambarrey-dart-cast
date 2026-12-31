using System.Text;

namespace SambarreyDart.Cast.Protocol;

/// <summary>
/// Encodeur et décodeur protobuf de <see cref="CastMessage"/>, écrits à la main.
///
/// Le message n'a que sept champs de deux sortes (varint et longueur préfixée) :
/// embarquer une bibliothèque protobuf et son générateur pour ça alourdirait l'app
/// sans rien apporter, surtout sur iOS où tout est compilé à l'avance.
/// </summary>
internal static class CastMessageCodec
{
    private const int WireVarint = 0;
    private const int WireFixed64 = 1;
    private const int WireLengthDelimited = 2;
    private const int WireFixed32 = 5;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    /// <summary>Taille en octets du message encodé, sans le préfixe de longueur de la trame.</summary>
    public static int GetEncodedSize(CastMessage message)
    {
        var size = 1 + VarintSize((ulong)message.ProtocolVersion)
                   + StringFieldSize(message.SourceId)
                   + StringFieldSize(message.DestinationId)
                   + StringFieldSize(message.Namespace)
                   + 1 + VarintSize((ulong)message.PayloadType);
        if (message.PayloadUtf8 is not null) size += StringFieldSize(message.PayloadUtf8);
        if (message.PayloadBinary is not null)
        {
            size += 1 + VarintSize((ulong)message.PayloadBinary.Length) + message.PayloadBinary.Length;
        }

        return size;
    }

    /// <summary>Encode le message protobuf seul (sans préfixe de longueur).</summary>
    public static byte[] Encode(CastMessage message)
    {
        var buffer = new byte[GetEncodedSize(message)];
        var written = Encode(message, buffer);
        if (written != buffer.Length) throw new CastProtocolException("Taille encodée incohérente.");
        return buffer;
    }

    /// <summary>Encode le message dans <paramref name="destination"/> et renvoie le nombre d'octets écrits.</summary>
    public static int Encode(CastMessage message, Span<byte> destination)
    {
        var position = 0;
        destination[position++] = 0x08; // champ 1, varint
        position += WriteVarint(destination[position..], (ulong)message.ProtocolVersion);
        position += WriteString(destination[position..], 0x12, message.SourceId);
        position += WriteString(destination[position..], 0x1A, message.DestinationId);
        position += WriteString(destination[position..], 0x22, message.Namespace);
        destination[position++] = 0x28; // champ 5, varint
        position += WriteVarint(destination[position..], (ulong)message.PayloadType);
        if (message.PayloadUtf8 is not null)
        {
            position += WriteString(destination[position..], 0x32, message.PayloadUtf8);
        }

        if (message.PayloadBinary is not null)
        {
            destination[position++] = 0x3A; // champ 7, longueur préfixée
            position += WriteVarint(destination[position..], (ulong)message.PayloadBinary.Length);
            message.PayloadBinary.CopyTo(destination[position..]);
            position += message.PayloadBinary.Length;
        }

        return position;
    }

    /// <summary>Décode un message protobuf. Les champs inconnus sont ignorés, comme le veut protobuf.</summary>
    public static CastMessage Decode(ReadOnlySpan<byte> data)
    {
        var protocolVersion = 0;
        var sourceId = "";
        var destinationId = "";
        var @namespace = "";
        var payloadType = CastPayloadType.String;
        string? payloadUtf8 = null;
        byte[]? payloadBinary = null;

        var position = 0;
        while (position < data.Length)
        {
            var tag = ReadVarint(data, ref position);
            var field = (int)(tag >> 3);
            var wireType = (int)(tag & 0x7);

            switch (wireType)
            {
                case WireVarint:
                    var value = ReadVarint(data, ref position);
                    if (field == 1) protocolVersion = (int)value;
                    else if (field == 5) payloadType = (CastPayloadType)(int)value;
                    break;

                case WireLengthDelimited:
                    var length = ReadVarint(data, ref position);
                    if (length > (ulong)(data.Length - position))
                    {
                        throw new CastProtocolException("Champ protobuf tronqué.");
                    }

                    var slice = data.Slice(position, (int)length);
                    position += (int)length;
                    switch (field)
                    {
                        case 2: sourceId = Utf8.GetString(slice); break;
                        case 3: destinationId = Utf8.GetString(slice); break;
                        case 4: @namespace = Utf8.GetString(slice); break;
                        case 6: payloadUtf8 = Utf8.GetString(slice); break;
                        case 7: payloadBinary = slice.ToArray(); break;
                    }

                    break;

                case WireFixed64:
                    Skip(data, ref position, 8);
                    break;

                case WireFixed32:
                    Skip(data, ref position, 4);
                    break;

                default:
                    throw new CastProtocolException($"Type de champ protobuf inconnu : {wireType}.");
            }
        }

        return new CastMessage
        {
            ProtocolVersion = protocolVersion,
            SourceId = sourceId,
            DestinationId = destinationId,
            Namespace = @namespace,
            PayloadType = payloadType,
            PayloadUtf8 = payloadUtf8,
            PayloadBinary = payloadBinary,
        };
    }

    /// <summary>Nombre d'octets d'un varint : 7 bits utiles par octet.</summary>
    public static int VarintSize(ulong value)
    {
        var size = 1;
        while (value >= 0x80)
        {
            value >>= 7;
            size++;
        }

        return size;
    }

    /// <summary>Écrit un varint (petit-boutiste, bit de poids fort = « il y a une suite »).</summary>
    public static int WriteVarint(Span<byte> destination, ulong value)
    {
        var position = 0;
        while (value >= 0x80)
        {
            destination[position++] = (byte)(value | 0x80);
            value >>= 7;
        }

        destination[position++] = (byte)value;
        return position;
    }

    /// <summary>Lit un varint et avance <paramref name="position"/>.</summary>
    public static ulong ReadVarint(ReadOnlySpan<byte> data, ref int position)
    {
        ulong result = 0;
        for (var shift = 0; shift < 70; shift += 7)
        {
            if (position >= data.Length) throw new CastProtocolException("Varint tronqué.");
            var b = data[position++];
            if (shift < 64) result |= (ulong)(b & 0x7F) << shift;
            if ((b & 0x80) == 0) return result;
        }

        throw new CastProtocolException("Varint trop long.");
    }

    private static int StringFieldSize(string value)
    {
        var bytes = Utf8.GetByteCount(value);
        return 1 + VarintSize((ulong)bytes) + bytes;
    }

    private static int WriteString(Span<byte> destination, byte tag, string value)
    {
        var bytes = Utf8.GetByteCount(value);
        var position = 0;
        destination[position++] = tag;
        position += WriteVarint(destination[position..], (ulong)bytes);
        position += Utf8.GetBytes(value, destination[position..]);
        return position;
    }

    private static void Skip(ReadOnlySpan<byte> data, ref int position, int count)
    {
        if (count > data.Length - position) throw new CastProtocolException("Champ protobuf tronqué.");
        position += count;
    }
}
