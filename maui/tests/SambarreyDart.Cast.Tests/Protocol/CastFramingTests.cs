using SambarreyDart.Cast.Protocol;

namespace SambarreyDart.Cast.Tests.Protocol;

public class CastFramingTests
{
    [Fact]
    public void La_trame_commence_par_la_longueur_sur_quatre_octets_gros_boutiste()
    {
        var message = CastMessage.Text("sender-0", "receiver-0", CastNamespaces.Heartbeat, CastPayloads.Ping);

        var frame = CastFraming.Frame(message);
        var body = CastMessageCodec.Encode(message);

        Assert.Equal(4 + body.Length, frame.Length);
        Assert.Equal(new byte[] { 0, 0, 0, (byte)body.Length }, frame[..4]);
        Assert.Equal(body, frame[4..]);
    }

    [Fact]
    public void Longueur_sur_plusieurs_octets()
    {
        var message = CastMessage.Text("sender-0", "transport-1", CastDefaults.Namespace, new string('x', 1000));

        var frame = CastFraming.Frame(message);
        var size = frame.Length - 4;

        Assert.Equal(new byte[] { 0, 0, (byte)(size >> 8), (byte)size }, frame[..4]);
    }

    [Fact]
    public async Task Lit_des_trames_arrivees_octet_par_octet()
    {
        var first = CastMessage.Text("a", "b", "ns", "{\"n\":1}");
        var second = CastMessage.Text("a", "b", "ns", new string('y', 5000));
        var bytes = CastFraming.Frame(first).Concat(CastFraming.Frame(second)).ToArray();
        using var stream = new TrickleStream(bytes);

        var readFirst = await CastFraming.ReadAsync(stream, CancellationToken.None);
        var readSecond = await CastFraming.ReadAsync(stream, CancellationToken.None);
        var end = await CastFraming.ReadAsync(stream, CancellationToken.None);

        Assert.Equal("{\"n\":1}", readFirst!.PayloadUtf8);
        Assert.Equal(new string('y', 5000), readSecond!.PayloadUtf8);
        Assert.Null(end);
    }

    [Fact]
    public async Task Ecrit_puis_relit_la_meme_chose()
    {
        using var stream = new MemoryStream();
        var message = CastMessage.Text("sender-0", "transport-9", CastDefaults.Namespace, "{\"type\":\"state\"}");

        await CastFraming.WriteAsync(stream, message, CancellationToken.None);
        stream.Position = 0;
        var read = await CastFraming.ReadAsync(stream, CancellationToken.None);

        Assert.Equal(message.SourceId, read!.SourceId);
        Assert.Equal(message.DestinationId, read.DestinationId);
        Assert.Equal(message.Namespace, read.Namespace);
        Assert.Equal(message.PayloadUtf8, read.PayloadUtf8);
    }

    [Fact]
    public async Task Flux_coupe_au_milieu_d_une_trame_est_une_erreur()
    {
        var frame = CastFraming.Frame(CastMessage.Text("a", "b", "ns", "{\"n\":1}"));

        using var cutInHeader = new MemoryStream(frame, 0, 2);
        await Assert.ThrowsAsync<EndOfStreamException>(() => CastFraming.ReadAsync(cutInHeader, CancellationToken.None));

        using var cutInBody = new MemoryStream(frame, 0, frame.Length - 1);
        await Assert.ThrowsAsync<EndOfStreamException>(() => CastFraming.ReadAsync(cutInBody, CancellationToken.None));
    }

    [Fact]
    public void Message_au_dela_de_64_Kio_est_refuse_a_l_ecriture()
    {
        var justUnder = CastMessage.Text("sender-0", "t", "ns", new string('x', 65000));
        var over = CastMessage.Text("sender-0", "t", "ns", new string('x', 66000));

        Assert.True(CastFraming.Frame(justUnder).Length <= 4 + CastFraming.MaxBodySize);
        Assert.Throws<CastProtocolException>(() => CastFraming.Frame(over));
    }

    [Fact]
    public async Task Trame_annoncee_trop_grande_est_refusee_a_la_lecture()
    {
        using var stream = new MemoryStream(new byte[] { 0x7F, 0xFF, 0xFF, 0xFF, 0x00 });

        await Assert.ThrowsAsync<CastProtocolException>(() => CastFraming.ReadAsync(stream, CancellationToken.None));
    }

    /// <summary>Flux qui ne rend qu'un octet par lecture, comme un réseau très fragmenté.</summary>
    private sealed class TrickleStream : MemoryStream
    {
        public TrickleStream(byte[] buffer) : base(buffer)
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 1));

        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 1)]);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, 1)], cancellationToken);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            base.ReadAsync(buffer, offset, Math.Min(count, 1), cancellationToken);
    }
}
