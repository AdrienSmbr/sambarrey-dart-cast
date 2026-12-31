namespace SambarreyDart.Cast.Protocol;

/// <summary>Nature de la charge utile d'un <see cref="CastMessage"/> (champ 5 du protobuf).</summary>
internal enum CastPayloadType
{
    String = 0,
    Binary = 1,
}

/// <summary>
/// Message du protocole Cast v2, tel que défini par <c>cast_channel.proto</c> :
/// 1 protocol_version, 2 source_id, 3 destination_id, 4 namespace, 5 payload_type,
/// 6 payload_utf8, 7 payload_binary.
/// </summary>
internal sealed record CastMessage
{
    /// <summary>Toujours 0 (CASTV2_1_0).</summary>
    public int ProtocolVersion { get; init; }

    public string SourceId { get; init; } = "";

    public string DestinationId { get; init; } = "";

    public string Namespace { get; init; } = "";

    public CastPayloadType PayloadType { get; init; }

    public string? PayloadUtf8 { get; init; }

    public byte[]? PayloadBinary { get; init; }

    /// <summary>Message texte, le seul genre que l'app envoie.</summary>
    public static CastMessage Text(string sourceId, string destinationId, string @namespace, string payload) => new()
    {
        SourceId = sourceId,
        DestinationId = destinationId,
        Namespace = @namespace,
        PayloadType = CastPayloadType.String,
        PayloadUtf8 = payload,
    };
}
