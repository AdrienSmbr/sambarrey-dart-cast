using SambarreyDart.Cast.Protocol;

namespace SambarreyDart.Cast.Tests.Protocol;

/// <summary>
/// Codec protobuf écrit à la main : les vecteurs attendus ont été calculés
/// indépendamment, octet par octet, d'après la définition de cast_channel.proto.
/// </summary>
public class CastMessageCodecTests
{
    private const string ConnectHex =
        "0800120873656E6465722D301A0A72656365697665722D30222875726E3A782D636173743A636F6D2E676F6F676C652E636173742E74702E636F6E6E656374696F6E280032127B2274797065223A22434F4E4E454354227D";

    private const string BinaryHex =
        "0800120873656E6465722D301A057765622D35221D75726E3A782D636173743A636F6D2E73616D6261727265792E6461727428013A04000102FF";

    /// <summary>Champs dans le désordre, entrecoupés de champs inconnus des quatre types de fil.</summary>
    private const string ShuffledHex =
        "32087B22C3A9223A317D48AC025100000000000000005D00000000620769676E6F72656422026E731A03647374120373726328000800";

    [Fact]
    public void Encode_un_message_texte_selon_le_vecteur_de_reference()
    {
        var message = CastMessage.Text(
            "sender-0",
            "receiver-0",
            "urn:x-cast:com.google.cast.tp.connection",
            "{\"type\":\"CONNECT\"}");

        var encoded = CastMessageCodec.Encode(message);

        Assert.Equal(ConnectHex, Convert.ToHexString(encoded));
        Assert.Equal(88, CastMessageCodec.GetEncodedSize(message));
    }

    [Fact]
    public void Decode_le_vecteur_de_reference()
    {
        var message = CastMessageCodec.Decode(Convert.FromHexString(ConnectHex));

        Assert.Equal(0, message.ProtocolVersion);
        Assert.Equal("sender-0", message.SourceId);
        Assert.Equal("receiver-0", message.DestinationId);
        Assert.Equal("urn:x-cast:com.google.cast.tp.connection", message.Namespace);
        Assert.Equal(CastPayloadType.String, message.PayloadType);
        Assert.Equal("{\"type\":\"CONNECT\"}", message.PayloadUtf8);
        Assert.Null(message.PayloadBinary);
    }

    [Fact]
    public void Encode_et_decode_une_charge_binaire()
    {
        var message = new CastMessage
        {
            SourceId = "sender-0",
            DestinationId = "web-5",
            Namespace = "urn:x-cast:com.sambarrey.dart",
            PayloadType = CastPayloadType.Binary,
            PayloadBinary = new byte[] { 0, 1, 2, 255 },
        };

        var encoded = CastMessageCodec.Encode(message);
        Assert.Equal(BinaryHex, Convert.ToHexString(encoded));

        var decoded = CastMessageCodec.Decode(encoded);
        Assert.Equal(CastPayloadType.Binary, decoded.PayloadType);
        Assert.Equal(new byte[] { 0, 1, 2, 255 }, decoded.PayloadBinary);
        Assert.Null(decoded.PayloadUtf8);
    }

    [Fact]
    public void Decode_des_champs_dans_le_desordre_et_ignore_les_champs_inconnus()
    {
        var message = CastMessageCodec.Decode(Convert.FromHexString(ShuffledHex));

        Assert.Equal("src", message.SourceId);
        Assert.Equal("dst", message.DestinationId);
        Assert.Equal("ns", message.Namespace);
        Assert.Equal("{\"é\":1}", message.PayloadUtf8);
        Assert.Equal(CastPayloadType.String, message.PayloadType);
    }

    [Fact]
    public void Un_message_vide_se_decode_avec_les_valeurs_par_defaut()
    {
        var message = CastMessageCodec.Decode(ReadOnlySpan<byte>.Empty);

        Assert.Equal("", message.SourceId);
        Assert.Equal("", message.Namespace);
        Assert.Null(message.PayloadUtf8);
    }

    [Theory]
    [InlineData(0UL, "00")]
    [InlineData(1UL, "01")]
    [InlineData(127UL, "7F")]
    [InlineData(128UL, "8001")]
    [InlineData(300UL, "AC02")]
    [InlineData(16383UL, "FF7F")]
    [InlineData(16384UL, "808001")]
    [InlineData(65536UL, "808004")]
    [InlineData(4294967295UL, "FFFFFFFF0F")]
    [InlineData(9223372036854775808UL, "80808080808080808001")]
    [InlineData(18446744073709551615UL, "FFFFFFFFFFFFFFFFFF01")]
    public void Varint_encode_et_decode_les_valeurs_charnieres(ulong value, string expectedHex)
    {
        var buffer = new byte[10];
        var written = CastMessageCodec.WriteVarint(buffer, value);

        Assert.Equal(expectedHex, Convert.ToHexString(buffer.AsSpan(0, written)));
        Assert.Equal(written, CastMessageCodec.VarintSize(value));

        var position = 0;
        Assert.Equal(value, CastMessageCodec.ReadVarint(buffer.AsSpan(0, written), ref position));
        Assert.Equal(written, position);
    }

    [Fact]
    public void Varint_tronque_ou_interminable_est_refuse()
    {
        Assert.Throws<CastProtocolException>(() =>
        {
            var position = 0;
            CastMessageCodec.ReadVarint(new byte[] { 0x80, 0x80 }, ref position);
        });
        Assert.Throws<CastProtocolException>(() =>
        {
            var position = 0;
            CastMessageCodec.ReadVarint(Enumerable.Repeat((byte)0x80, 11).ToArray(), ref position);
        });
    }

    [Theory]
    [InlineData(127)]
    [InlineData(128)]
    [InlineData(16383)]
    [InlineData(16384)]
    [InlineData(60000)]
    public void Grand_message_aller_retour_aux_frontieres_de_longueur(int payloadLength)
    {
        // Des accents pour que la longueur en octets diffère de la longueur en caractères.
        var payload = new string('é', payloadLength / 2) + new string('x', payloadLength - payloadLength / 2 * 2);
        var message = CastMessage.Text("sender-0", "transport-1", CastDefaults.Namespace, payload);

        var encoded = CastMessageCodec.Encode(message);
        var decoded = CastMessageCodec.Decode(encoded);

        Assert.Equal(CastMessageCodec.GetEncodedSize(message), encoded.Length);
        Assert.Equal(payload, decoded.PayloadUtf8);
        Assert.Equal("transport-1", decoded.DestinationId);
    }

    [Fact]
    public void Champ_tronque_est_refuse()
    {
        var encoded = Convert.FromHexString(ConnectHex);

        Assert.Throws<CastProtocolException>(() => CastMessageCodec.Decode(encoded.AsSpan(0, encoded.Length - 3)));
        // Champ 2 annoncé sur 100 octets alors qu'il n'en reste que 2.
        Assert.Throws<CastProtocolException>(() => CastMessageCodec.Decode(new byte[] { 0x12, 0x64, 0x41, 0x42 }));
        // Champ 64 bits coupé.
        Assert.Throws<CastProtocolException>(() => CastMessageCodec.Decode(new byte[] { 0x51, 0x00 }));
    }

    [Fact]
    public void Type_de_fil_inconnu_est_refuse()
    {
        // Champ 1 avec le type de fil 3 (groupe), jamais utilisé par Cast.
        Assert.Throws<CastProtocolException>(() => CastMessageCodec.Decode(new byte[] { 0x0B }));
    }
}
