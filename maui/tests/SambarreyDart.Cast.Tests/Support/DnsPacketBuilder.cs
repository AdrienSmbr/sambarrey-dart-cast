using System.Net;
using System.Text;

namespace SambarreyDart.Cast.Tests.Support;

/// <summary>
/// Fabrique des paquets DNS pour les tests, indépendamment du décodeur testé, avec
/// la compression de noms qu'emploient les vrais répondeurs mDNS.
/// </summary>
internal sealed class DnsPacketBuilder
{
    private readonly List<byte> _bytes = new();
    private readonly Dictionary<string, int> _nameOffsets = new(StringComparer.OrdinalIgnoreCase);
    private readonly bool _compress;
    private readonly byte _ttl;
    private int _records;

    public DnsPacketBuilder(bool compress = true, ushort flags = 0x8400, byte ttl = 120)
    {
        _compress = compress;
        _ttl = ttl;
        _bytes.AddRange(new byte[12]);
        _bytes[2] = (byte)(flags >> 8);
        _bytes[3] = (byte)flags;
    }

    public DnsPacketBuilder Ptr(string name, string target)
    {
        var lengthAt = StartRecord(name, 12);
        WriteName(target);
        return EndRecord(lengthAt);
    }

    public DnsPacketBuilder Srv(string name, string target, int port)
    {
        var lengthAt = StartRecord(name, 33);
        WriteUInt16(0);
        WriteUInt16(0);
        WriteUInt16(port);
        WriteName(target);
        return EndRecord(lengthAt);
    }

    public DnsPacketBuilder Txt(string name, params string[] entries)
    {
        var lengthAt = StartRecord(name, 16);
        foreach (var entry in entries)
        {
            var bytes = Encoding.UTF8.GetBytes(entry);
            _bytes.Add((byte)bytes.Length);
            _bytes.AddRange(bytes);
        }

        return EndRecord(lengthAt);
    }

    public DnsPacketBuilder A(string name, string address)
    {
        var lengthAt = StartRecord(name, 1);
        _bytes.AddRange(IPAddress.Parse(address).GetAddressBytes());
        return EndRecord(lengthAt);
    }

    public DnsPacketBuilder Aaaa(string name, string address)
    {
        var lengthAt = StartRecord(name, 28);
        _bytes.AddRange(IPAddress.Parse(address).GetAddressBytes());
        return EndRecord(lengthAt);
    }

    /// <summary>Enregistrement d'un type que la découverte ne connaît pas (NSEC, par exemple).</summary>
    public DnsPacketBuilder Unknown(string name, ushort type, params byte[] data)
    {
        var lengthAt = StartRecord(name, type);
        _bytes.AddRange(data);
        return EndRecord(lengthAt);
    }

    public byte[] Build()
    {
        var packet = _bytes.ToArray();
        // Tout est rangé dans la section « réponses » : le décodeur traite les sections à l'identique.
        packet[6] = (byte)(_records >> 8);
        packet[7] = (byte)_records;
        return packet;
    }

    private int StartRecord(string name, ushort type)
    {
        WriteName(name);
        WriteUInt16(type);
        WriteUInt16(0x8001); // classe IN, avec le bit de vidage de cache des réponses mDNS
        _bytes.AddRange(new byte[] { 0, 0, 0, _ttl }); // durée de vie
        var lengthAt = _bytes.Count;
        WriteUInt16(0);
        return lengthAt;
    }

    private DnsPacketBuilder EndRecord(int lengthAt)
    {
        var length = _bytes.Count - lengthAt - 2;
        _bytes[lengthAt] = (byte)(length >> 8);
        _bytes[lengthAt + 1] = (byte)length;
        _records++;
        return this;
    }

    private void WriteName(string name)
    {
        var labels = name.Split('.', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < labels.Length; i++)
        {
            var suffix = string.Join('.', labels[i..]);
            if (_compress && _nameOffsets.TryGetValue(suffix, out var offset))
            {
                _bytes.Add((byte)(0xC0 | (offset >> 8)));
                _bytes.Add((byte)offset);
                return;
            }

            _nameOffsets.TryAdd(suffix, _bytes.Count);
            var bytes = Encoding.UTF8.GetBytes(labels[i]);
            _bytes.Add((byte)bytes.Length);
            _bytes.AddRange(bytes);
        }

        _bytes.Add(0);
    }

    private void WriteUInt16(int value)
    {
        _bytes.Add((byte)(value >> 8));
        _bytes.Add((byte)value);
    }
}
