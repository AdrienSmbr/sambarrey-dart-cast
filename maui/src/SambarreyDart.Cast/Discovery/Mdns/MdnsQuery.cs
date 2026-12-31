using System.Text;

namespace SambarreyDart.Cast.Discovery.Mdns;

/// <summary>Fabrication de la question mDNS « qui propose ce service ? ».</summary>
internal static class MdnsQuery
{
    private const ushort ClassInternet = 0x0001;

    /// <summary>
    /// Bit « réponse en monodiffusion souhaitée » (RFC 6762, 5.4) : le répondeur
    /// s'adresse directement à nous plutôt qu'à tout le réseau.
    /// </summary>
    private const ushort UnicastResponse = 0x8000;

    /// <summary>Construit une question PTR pour <paramref name="serviceName"/> (par exemple <c>_googlecast._tcp.local</c>).</summary>
    public static byte[] Build(string serviceName, bool unicastResponse = true)
    {
        var labels = serviceName.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var size = 12 + 1 + 4;
        foreach (var label in labels) size += 1 + Encoding.UTF8.GetByteCount(label);

        var packet = new byte[size];
        // Identifiant 0 et drapeaux 0 : une question mDNS standard. Une seule question.
        packet[5] = 1;

        var position = 12;
        foreach (var label in labels)
        {
            var written = Encoding.UTF8.GetBytes(label, packet.AsSpan(position + 1));
            packet[position] = (byte)written;
            position += 1 + written;
        }

        packet[position++] = 0;
        packet[position++] = 0;
        packet[position++] = (byte)DnsRecordType.Ptr;
        var questionClass = (ushort)(ClassInternet | (unicastResponse ? UnicastResponse : 0));
        packet[position++] = (byte)(questionClass >> 8);
        packet[position] = (byte)questionClass;
        return packet;
    }
}
