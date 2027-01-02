using System.Net;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Cast.Discovery.Mdns;
using SambarreyDart.Cast.Tests.Support;

namespace SambarreyDart.Cast.Tests.Discovery;

public class MdnsParsingTests
{
    private const string Service = "_googlecast._tcp.local";
    private const string Instance = "Chromecast-3f9a1c._googlecast._tcp.local";
    private const string HostName = "3f9a1c00-aaaa-bbbb-cccc-ddddeeeeffff.local";

    private static readonly IPAddress Source = IPAddress.Parse("192.168.1.77");

    [Fact]
    public void La_question_PTR_correspond_au_vecteur_de_reference()
    {
        var query = MdnsQuery.Build(Service);

        Assert.Equal(
            "0000000000010000000000000B5F676F6F676C6563617374045F746370056C6F63616C00000C8001",
            Convert.ToHexString(query));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Decode_une_reponse_de_Chromecast_avec_ou_sans_compression(bool compress)
    {
        var packet = ChromecastResponse(compress);

        Assert.True(DnsMessage.TryParse(packet, out var message));
        Assert.True(message.IsResponse);
        Assert.Equal(4, message.Records.Count);

        var ptr = message.Records[0];
        Assert.Equal(DnsRecordType.Ptr, ptr.Type);
        Assert.Equal(Service, ptr.Name);
        Assert.Equal(Instance, ptr.Target);
        Assert.Equal(120u, ptr.Ttl);

        var txt = message.Records[1];
        Assert.Equal(DnsRecordType.Txt, txt.Type);
        Assert.Equal(Instance, txt.Name);
        Assert.Equal("Télé du salon", txt.Text!["fn"]);
        Assert.Equal("Chromecast", txt.Text["md"]);
        Assert.Equal("3f9a1c00aaaabbbbccccddddeeeeffff", txt.Text["id"]);
        Assert.Equal("a=b", txt.Text["rs"]);
        Assert.False(txt.Text.ContainsKey("sansvaleur"));

        var srv = message.Records[2];
        Assert.Equal(DnsRecordType.Srv, srv.Type);
        Assert.Equal(HostName, srv.Target);
        Assert.Equal(8009, srv.Port);

        var a = message.Records[3];
        Assert.Equal(DnsRecordType.A, a.Type);
        Assert.Equal(HostName, a.Name);
        Assert.Equal(IPAddress.Parse("192.168.1.42"), a.Address);
    }

    [Fact]
    public void Assemble_un_appareil_complet()
    {
        var device = Assert.Single(Resolve(ChromecastResponse(compress: true)));

        Assert.Equal("3f9a1c00aaaabbbbccccddddeeeeffff", device.Id);
        Assert.Equal("Télé du salon", device.Name);
        Assert.Equal("192.168.1.42", device.Host);
        Assert.Equal(8009, device.Port);
        Assert.Equal("Chromecast", device.Model);
        Assert.False(device.IsManual);
    }

    [Fact]
    public void Sans_enregistrement_A_l_adresse_est_celle_d_ou_vient_la_reponse()
    {
        var packet = new DnsPacketBuilder()
            .Ptr(Service, Instance)
            .Txt(Instance, "id=abc", "fn=Chambre")
            .Srv(Instance, HostName, 8009)
            .Build();

        var device = Assert.Single(Resolve(packet));

        Assert.Equal("192.168.1.77", device.Host);
        Assert.Equal("Chambre", device.Name);
    }

    [Fact]
    public void Sans_nom_convivial_le_nom_est_celui_de_l_instance()
    {
        var packet = new DnsPacketBuilder()
            .Ptr(Service, Instance)
            .Txt(Instance, "md=Chromecast Ultra")
            .Srv(Instance, HostName, 8009)
            .A(HostName, "10.0.0.5")
            .Build();

        var device = Assert.Single(Resolve(packet));

        Assert.Equal("Chromecast-3f9a1c", device.Name);
        Assert.Equal("Chromecast-3f9a1c", device.Id);
        Assert.Equal("Chromecast Ultra", device.Model);
    }

    [Fact]
    public void Un_groupe_garde_son_port_particulier()
    {
        const string group = "Google-Cast-Group-77aa._googlecast._tcp.local";
        var packet = new DnsPacketBuilder()
            .Ptr(Service, group)
            .Txt(group, "id=77aa", "fn=Toute la maison", "md=Google Cast Group")
            .Srv(group, HostName, 32187)
            .A(HostName, "192.168.1.42")
            .Build();

        var device = Assert.Single(Resolve(packet));

        Assert.Equal(32187, device.Port);
        Assert.Equal("Google Cast Group", device.Model);
    }

    [Fact]
    public void Les_enregistrements_peuvent_arriver_en_plusieurs_paquets()
    {
        var resolver = new MdnsCastDeviceResolver();
        Add(resolver, new DnsPacketBuilder().Ptr(Service, Instance).Srv(Instance, HostName, 8009).Build());

        // Tant que le TXT manque l'appareil n'est pas annoncé, sauf en fin de recherche.
        Assert.Empty(resolver.Resolve());
        var partial = Assert.Single(resolver.Resolve(includePartial: true));
        Assert.Equal("Chromecast-3f9a1c", partial.Name);
        Assert.Equal("192.168.1.77", partial.Host);

        Add(resolver, new DnsPacketBuilder().Txt(Instance, "id=abc", "fn=Salon").A(HostName, "192.168.1.42").Build());

        var device = Assert.Single(resolver.Resolve());
        Assert.Equal("Salon", device.Name);
        Assert.Equal("192.168.1.42", device.Host);
        Assert.Equal("abc", device.Id);
    }

    [Fact]
    public void Un_groupe_n_est_pas_annonce_avant_que_son_port_soit_connu()
    {
        var resolver = new MdnsCastDeviceResolver();
        Add(resolver, new DnsPacketBuilder().Ptr(Service, Instance).Txt(Instance, "id=abc", "fn=Maison").Build());

        Assert.Empty(resolver.Resolve());
        Assert.Equal(CastDefaults.Port, Assert.Single(resolver.Resolve(includePartial: true)).Port);

        Add(resolver, new DnsPacketBuilder().Srv(Instance, HostName, 32187).Build());

        Assert.Equal(32187, Assert.Single(resolver.Resolve()).Port);
    }

    [Fact]
    public void Un_appareil_qui_quitte_le_reseau_n_est_pas_propose()
    {
        var packet = new DnsPacketBuilder(ttl: 0)
            .Ptr(Service, Instance)
            .Srv(Instance, HostName, 8009)
            .Txt(Instance, "id=abc", "fn=Salon")
            .A(HostName, "192.168.1.42")
            .Build();

        Assert.Empty(Resolve(packet));
    }

    [Fact]
    public void Plusieurs_appareils_dans_l_ordre_de_decouverte()
    {
        const string second = "Chromecast-bbbb._googlecast._tcp.local";
        var resolver = new MdnsCastDeviceResolver();
        Add(resolver, ChromecastResponse(compress: true));
        Add(resolver, new DnsPacketBuilder()
            .Ptr(Service, second)
            .Txt(second, "id=bbbb", "fn=Bureau")
            .Srv(second, "bbbb.local", 8009)
            .A("bbbb.local", "192.168.1.43")
            .Build());
        // Une seconde réponse du premier ne crée pas de doublon.
        Add(resolver, ChromecastResponse(compress: false));

        var devices = resolver.Resolve();

        Assert.Equal(new[] { "Télé du salon", "Bureau" }, devices.Select(device => device.Name));
    }

    [Fact]
    public void Les_autres_services_et_les_types_inconnus_sont_ignores()
    {
        var packet = new DnsPacketBuilder()
            .Ptr("_airplay._tcp.local", "Apple TV._airplay._tcp.local")
            .Txt("Apple TV._airplay._tcp.local", "fn=Pas un Chromecast")
            .Srv("Apple TV._airplay._tcp.local", "appletv.local", 7000)
            .Aaaa("appletv.local", "fe80::1")
            .Unknown("appletv.local", 47, 1, 2, 3)
            .A("appletv.local", "192.168.1.50")
            .Build();

        Assert.True(DnsMessage.TryParse(packet, out var message));
        Assert.Equal(5, message.Records.Count);
        Assert.Empty(Resolve(packet));
    }

    [Fact]
    public void Une_question_n_est_pas_une_reponse()
    {
        Assert.True(DnsMessage.TryParse(MdnsQuery.Build(Service), out var message));
        Assert.False(message.IsResponse);
        Assert.Empty(message.Records);
    }

    [Fact]
    public void Un_paquet_tronque_n_importe_ou_ne_leve_jamais_d_exception()
    {
        var packet = ChromecastResponse(compress: true);

        for (var length = 0; length < packet.Length; length++)
        {
            // Peu importe le verdict : il ne doit simplement rien lever.
            DnsMessage.TryParse(packet.AsSpan(0, length), out _);
        }

        Assert.False(DnsMessage.TryParse(packet.AsSpan(0, 11), out _));
        Assert.False(DnsMessage.TryParse(packet.AsSpan(0, packet.Length - 1), out _));
    }

    [Fact]
    public void Un_pointeur_de_compression_qui_boucle_est_refuse()
    {
        // En-tête annonçant une réponse, dont le nom pointe sur lui-même.
        var packet = new byte[] { 0, 0, 0x84, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0xC0, 0x0C, 0, 12, 0, 1, 0, 0, 0, 0, 0, 0 };

        Assert.False(DnsMessage.TryParse(packet, out _));
    }

    [Fact]
    public void Du_bruit_aleatoire_ne_leve_jamais_d_exception()
    {
        var random = new Random(301);
        var noise = new byte[512];
        for (var i = 0; i < 2000; i++)
        {
            random.NextBytes(noise);
            DnsMessage.TryParse(noise.AsSpan(0, random.Next(noise.Length)), out _);
        }
    }

    private static byte[] ChromecastResponse(bool compress) =>
        new DnsPacketBuilder(compress)
            .Ptr(Service, Instance)
            .Txt(
                Instance,
                "id=3f9a1c00aaaabbbbccccddddeeeeffff",
                "cd=ABCDEF",
                "rm=",
                "ve=05",
                "md=Chromecast",
                "ic=/setup/icon.png",
                "fn=Télé du salon",
                "ca=463365",
                "st=0",
                "bs=FA8FCA000000",
                "nf=1",
                "rs=a=b",
                "sansvaleur")
            .Srv(Instance, HostName, 8009)
            .A(HostName, "192.168.1.42")
            .Build();

    private static IReadOnlyList<CastDevice> Resolve(byte[] packet)
    {
        var resolver = new MdnsCastDeviceResolver();
        Add(resolver, packet);
        return resolver.Resolve();
    }

    private static void Add(MdnsCastDeviceResolver resolver, byte[] packet)
    {
        Assert.True(DnsMessage.TryParse(packet, out var message));
        resolver.Add(message, Source);
    }
}
