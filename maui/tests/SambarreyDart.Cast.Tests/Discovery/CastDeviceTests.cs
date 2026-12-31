using SambarreyDart.Cast.Discovery;

namespace SambarreyDart.Cast.Tests.Discovery;

public class CastDeviceTests
{
    [Fact]
    public void Saisie_manuelle_d_une_adresse()
    {
        var device = CastDevice.FromHost("  Télé du club ", " 192.168.1.20 ");

        Assert.Equal("Télé du club", device.Name);
        Assert.Equal("192.168.1.20", device.Host);
        Assert.Equal(8009, device.Port);
        Assert.Equal("manual:192.168.1.20:8009", device.Id);
        Assert.True(device.IsManual);
        Assert.Null(device.Model);
    }

    [Fact]
    public void Saisie_manuelle_sans_nom_ou_avec_un_port_absurde()
    {
        var device = CastDevice.FromHost("", "Chromecast.local", 0);

        Assert.Equal("Chromecast.local", device.Name);
        Assert.Equal(8009, device.Port);
        Assert.Equal("manual:chromecast.local:8009", device.Id);
        Assert.Equal(32187, CastDevice.FromHost("Groupe", "10.0.0.2", 32187).Port);
    }

    [Fact]
    public void Un_appareil_memorise_se_retrouve_a_l_identique()
    {
        var device = new CastDevice("3f9a1c", "Télé \"du\" salon", "192.168.1.42", 8009, "Chromecast");

        Assert.True(CastDevice.TryDeserialize(device.Serialize(), out var restored));
        Assert.Equal(device, restored);

        var manual = CastDevice.FromHost("Club", "10.0.0.9", 8010);
        Assert.True(CastDevice.TryDeserialize(manual.Serialize(), out var restoredManual));
        Assert.Equal(manual, restoredManual);
        Assert.True(restoredManual.IsManual);
    }

    [Fact]
    public void La_forme_memorisee_est_un_JSON_stable()
    {
        var device = new CastDevice("abc", "Salon", "192.168.1.42", 8009, "Chromecast");

        Assert.Equal(
            "{\"id\":\"abc\",\"name\":\"Salon\",\"host\":\"192.168.1.42\",\"port\":8009,\"model\":\"Chromecast\"}",
            device.Serialize());
    }

    [Fact]
    public void Champs_facultatifs_absents()
    {
        Assert.True(CastDevice.TryDeserialize("{\"host\":\"192.168.1.42\"}", out var device));

        Assert.Equal("192.168.1.42", device.Host);
        Assert.Equal("192.168.1.42", device.Name);
        Assert.Equal(8009, device.Port);
        Assert.Equal("manual:192.168.1.42:8009", device.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("192.168.1.42")]
    [InlineData("{\"name\":\"sans adresse\"}")]
    [InlineData("{\"host\":\"\"}")]
    [InlineData("[\"host\"]")]
    [InlineData("{\"host\":")]
    public void Une_valeur_absente_ou_abimee_ne_donne_rien_sans_exception(string? serialized)
    {
        Assert.False(CastDevice.TryDeserialize(serialized, out var device));
        Assert.Null(device);
    }
}
