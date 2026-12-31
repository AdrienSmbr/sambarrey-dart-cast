using System.Buffers.Binary;
using System.Net;
using System.Text;

namespace SambarreyDart.Cast.Discovery.Mdns;

/// <summary>Types d'enregistrements DNS utiles à la découverte de services.</summary>
internal static class DnsRecordType
{
    public const ushort A = 1;
    public const ushort Ptr = 12;
    public const ushort Txt = 16;
    public const ushort Aaaa = 28;
    public const ushort Srv = 33;
}

/// <summary>Un enregistrement d'une réponse DNS, réduit à ce que la découverte en lit.</summary>
internal sealed record DnsRecord(string Name, ushort Type, uint Ttl)
{
    /// <summary>Nom visé par un PTR (instance de service) ou un SRV (nom d'hôte).</summary>
    public string? Target { get; init; }

    /// <summary>Port d'un SRV.</summary>
    public int Port { get; init; }

    /// <summary>Adresse d'un A ou d'un AAAA.</summary>
    public IPAddress? Address { get; init; }

    /// <summary>Paires clé=valeur d'un TXT.</summary>
    public IReadOnlyDictionary<string, string>? Text { get; init; }
}

/// <summary>
/// Message DNS décodé. Le décodeur ne retient que les enregistrements PTR, SRV, TXT,
/// A et AAAA, toutes sections confondues : un Chromecast met le PTR en réponse et
/// le reste en « informations supplémentaires ».
/// </summary>
internal sealed record DnsMessage(bool IsResponse, IReadOnlyList<DnsRecord> Records)
{
    private const int HeaderSize = 12;

    /// <summary>Garde-fou contre les pointeurs de compression qui tournent en rond.</summary>
    private const int MaxPointerJumps = 32;

    /// <summary>
    /// Décode un paquet. Un paquet abîmé ou tronqué donne <c>false</c> : sur un réseau
    /// local on reçoit de tout, rien de tout ça ne doit lever d'exception.
    /// </summary>
    public static bool TryParse(ReadOnlySpan<byte> data, out DnsMessage message)
    {
        message = null!;
        if (data.Length < HeaderSize) return false;

        var flags = BinaryPrimitives.ReadUInt16BigEndian(data[2..]);
        var questions = BinaryPrimitives.ReadUInt16BigEndian(data[4..]);
        var recordCount = BinaryPrimitives.ReadUInt16BigEndian(data[6..])
                          + BinaryPrimitives.ReadUInt16BigEndian(data[8..])
                          + BinaryPrimitives.ReadUInt16BigEndian(data[10..]);

        var offset = HeaderSize;
        for (var i = 0; i < questions; i++)
        {
            if (!TryReadName(data, ref offset, out _)) return false;
            if (offset + 4 > data.Length) return false;
            offset += 4;
        }

        var records = new List<DnsRecord>(recordCount);
        for (var i = 0; i < recordCount; i++)
        {
            if (!TryReadName(data, ref offset, out var name)) return false;
            if (offset + 10 > data.Length) return false;

            var type = BinaryPrimitives.ReadUInt16BigEndian(data[offset..]);
            var ttl = BinaryPrimitives.ReadUInt32BigEndian(data[(offset + 4)..]);
            var length = BinaryPrimitives.ReadUInt16BigEndian(data[(offset + 8)..]);
            offset += 10;
            if (offset + length > data.Length) return false;

            var record = ReadRecord(data, offset, length, name, type, ttl);
            if (record is not null) records.Add(record);
            offset += length;
        }

        message = new DnsMessage((flags & 0x8000) != 0, records);
        return true;
    }

    private static DnsRecord? ReadRecord(ReadOnlySpan<byte> data, int offset, int length, string name, ushort type, uint ttl)
    {
        var rdata = data.Slice(offset, length);
        switch (type)
        {
            case DnsRecordType.Ptr:
            {
                var position = offset;
                return TryReadName(data, ref position, out var target)
                    ? new DnsRecord(name, type, ttl) { Target = target }
                    : null;
            }

            case DnsRecordType.Srv:
            {
                // priorité (2), poids (2), port (2), puis le nom d'hôte.
                if (length < 7) return null;
                var port = BinaryPrimitives.ReadUInt16BigEndian(rdata[4..]);
                var position = offset + 6;
                return TryReadName(data, ref position, out var target)
                    ? new DnsRecord(name, type, ttl) { Target = target, Port = port }
                    : null;
            }

            case DnsRecordType.Txt:
                return new DnsRecord(name, type, ttl) { Text = ReadText(rdata) };

            case DnsRecordType.A when length == 4:
            case DnsRecordType.Aaaa when length == 16:
                return new DnsRecord(name, type, ttl) { Address = new IPAddress(rdata) };

            default:
                return null;
        }
    }

    /// <summary>Un TXT est une suite de chaînes préfixées par leur longueur, chacune de la forme clé=valeur.</summary>
    private static IReadOnlyDictionary<string, string> ReadText(ReadOnlySpan<byte> rdata)
    {
        var text = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var position = 0;
        while (position < rdata.Length)
        {
            int length = rdata[position++];
            if (length > rdata.Length - position) break;

            var entry = Encoding.UTF8.GetString(rdata.Slice(position, length));
            position += length;

            var separator = entry.IndexOf('=');
            if (separator <= 0) continue;
            text[entry[..separator]] = entry[(separator + 1)..];
        }

        return text;
    }

    /// <summary>
    /// Lit un nom de domaine, en suivant les pointeurs de compression. Après l'appel,
    /// <paramref name="offset"/> est placé juste après le nom tel qu'il est écrit à
    /// cet endroit (un pointeur compte pour deux octets).
    /// </summary>
    private static bool TryReadName(ReadOnlySpan<byte> data, ref int offset, out string name)
    {
        name = "";
        var builder = new StringBuilder();
        var position = offset;
        var jumped = false;
        var jumps = 0;

        while (true)
        {
            if (position >= data.Length) return false;
            int length = data[position];

            if (length == 0)
            {
                if (!jumped) offset = position + 1;
                break;
            }

            if ((length & 0xC0) == 0xC0)
            {
                if (position + 1 >= data.Length) return false;
                if (!jumped) offset = position + 2;
                jumped = true;
                if (++jumps > MaxPointerJumps) return false;
                position = ((length & 0x3F) << 8) | data[position + 1];
                continue;
            }

            if ((length & 0xC0) != 0) return false;
            if (position + 1 + length > data.Length) return false;

            if (builder.Length > 0) builder.Append('.');
            builder.Append(Encoding.UTF8.GetString(data.Slice(position + 1, length)));
            position += 1 + length;
        }

        name = builder.ToString();
        return true;
    }
}
