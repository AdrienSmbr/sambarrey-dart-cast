using SambarreyDart.Cast.Protocol;
using SambarreyDart.Cast.Tests.Support;

namespace SambarreyDart.Cast.Tests;

/// <summary>Battement de coeur, détection de coupure et reconnexion automatique.</summary>
public class CastClientResilienceTests
{
    [Fact]
    public async Task Le_client_envoie_des_PING_reguliers_a_la_plateforme()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness(heartbeatIntervalMs: 50);
        await harness.ConnectAsync(fake);

        await Wait.UntilAsync(() => fake.PingCount >= 3, "trois PING reçus");

        var ping = fake.Received.First(message => message.Namespace == CastNamespaces.Heartbeat);
        Assert.Equal("{\"type\":\"PING\"}", ping.PayloadUtf8);
        Assert.Equal("sender-0", ping.SourceId);
        Assert.Equal("receiver-0", ping.DestinationId);
        Assert.Equal(CastConnectionState.Connected, harness.Client.State);
    }

    [Fact]
    public async Task Le_client_repond_PONG_aux_PING_de_l_appareil()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);

        await fake.SendPingAsync();

        await Wait.UntilAsync(() => fake.PongCount == 1, "PONG reçu");
        var pong = fake.Received.Single(message => message.PayloadUtf8 == "{\"type\":\"PONG\"}");
        Assert.Equal(CastNamespaces.Heartbeat, pong.Namespace);
        Assert.Equal("receiver-0", pong.DestinationId);
    }

    [Fact]
    public async Task Un_appareil_bavard_mais_sans_PONG_reste_considere_comme_vivant()
    {
        await using var fake = FakeChromecast.Start();
        fake.AnswerPings = false;
        await using var harness = new CastClientHarness(heartbeatIntervalMs: 50, heartbeatTimeoutMs: 500);
        await harness.ConnectAsync(fake);

        // Tout message reçu prouve que la liaison vit, pas seulement les PONG.
        for (var i = 0; i < 30; i++)
        {
            await fake.SendPingAsync();
            await Task.Delay(40);
        }

        Assert.Equal(CastConnectionState.Connected, harness.Client.State);
        Assert.Equal(1, fake.ConnectionCount);
    }

    [Fact]
    public async Task Silence_de_l_appareil_detecte_comme_une_coupure()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness(autoReconnect: false, heartbeatIntervalMs: 50, heartbeatTimeoutMs: 250);
        await harness.ConnectAsync(fake);

        fake.Frozen = true;

        await harness.WaitForStateAsync(CastConnectionState.Error);
        Assert.NotNull(harness.Client.LastError);
        Assert.Equal(CastSendResult.NotConnected, await harness.SendAsync("{}"));
        Assert.Equal(
            new[] { CastConnectionState.Connecting, CastConnectionState.Connected, CastConnectionState.Error },
            harness.States);
        Assert.Empty(harness.Reconnections);
    }

    [Fact]
    public async Task Apres_un_silence_le_client_se_reconnecte_et_rejoint_la_page()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness(heartbeatIntervalMs: 50, heartbeatTimeoutMs: 250);
        await harness.ConnectAsync(fake);
        var transportId = fake.Applications[0].TransportId;

        fake.Frozen = true;
        await harness.WaitForStateAsync(CastConnectionState.Connecting);
        fake.Frozen = false;

        await Wait.UntilAsync(() => harness.Reconnections.Count == 1, "évènement de reconnexion");
        Assert.Equal(CastConnectionState.Connected, harness.Client.State);
        Assert.False(harness.Reconnections[0].Relaunched);
        Assert.Equal(1, fake.LaunchCount);
        Assert.Equal(
            new[]
            {
                CastConnectionState.Connecting, CastConnectionState.Connected,
                CastConnectionState.Connecting, CastConnectionState.Connected,
            },
            harness.States);

        Assert.Equal(CastSendResult.Sent, await harness.SendAsync("{\"type\":\"state\"}"));
        await Wait.UntilAsync(() => fake.ApplicationMessages.Count == 1, "message reçu après reconnexion");
        Assert.Equal(transportId, fake.ApplicationMessages[0].TransportId);
    }

    [Fact]
    public async Task Coupure_reseau_puis_reconnexion_et_rejeu_du_dernier_etat()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        var lastState = "{\"type\":\"state\",\"turnIndex\":1}";
        // Ce que fait l'app : rejouer son dernier état quand la télé revient.
        harness.Client.Reconnected += (_, _) => _ = harness.Client.SendAsync(CastDefaults.Namespace, lastState);
        await harness.ConnectAsync(fake);
        await harness.SendAsync(lastState);
        await Wait.UntilAsync(() => fake.ApplicationMessages.Count == 1, "premier état reçu");

        fake.GoOffline();
        await harness.WaitForStateAsync(CastConnectionState.Connecting);
        // Une fléchette lancée pendant la coupure : rien ne part, mais l'app retient l'état.
        lastState = "{\"type\":\"state\",\"turnIndex\":2}";
        var during = await harness.SendAsync(lastState);
        fake.Listen();

        await Wait.UntilAsync(() => fake.ApplicationMessages.Count == 2, "dernier état rejoué après reconnexion");
        Assert.Equal(CastSendResult.NotConnected, during);
        Assert.Equal("{\"type\":\"state\",\"turnIndex\":2}", fake.ApplicationMessages[1].Payload);
        Assert.Equal(2, fake.ConnectionCount);
        Assert.Equal(1, fake.LaunchCount);
        Assert.False(Assert.Single(harness.Reconnections).Relaunched);
        Assert.Equal(CastConnectionState.Connected, harness.Client.State);
    }

    [Fact]
    public async Task Connexion_coupee_net_la_liaison_revient_toute_seule()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);

        fake.DropConnections();

        await Wait.UntilAsync(() => harness.Reconnections.Count == 1, "évènement de reconnexion");
        Assert.Equal(CastConnectionState.Connected, harness.Client.State);
        Assert.Equal(2, fake.ConnectionCount);
        Assert.Equal(1, fake.LaunchCount);
        Assert.Equal(
            new[]
            {
                CastConnectionState.Connecting, CastConnectionState.Connected,
                CastConnectionState.Connecting, CastConnectionState.Connected,
            },
            harness.States);
        Assert.Equal(CastSendResult.Sent, await harness.SendAsync("{}"));
    }

    [Fact]
    public async Task Chromecast_redemarre_la_page_est_relancee_a_la_reconnexion()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);

        fake.Unplug();
        await harness.WaitForStateAsync(CastConnectionState.Connecting);
        await Task.Delay(300);
        Assert.Equal(CastConnectionState.Connecting, harness.Client.State);
        fake.Listen();

        await Wait.UntilAsync(() => harness.Reconnections.Count == 1, "évènement de reconnexion");
        Assert.True(harness.Reconnections[0].Relaunched);
        Assert.Equal(2, fake.LaunchCount);
        Assert.Equal(CastConnectionState.Connected, harness.Client.State);
        Assert.Equal(CastSendResult.Sent, await harness.SendAsync("{}"));
    }

    [Fact]
    public async Task Sans_relance_a_la_reconnexion_une_page_disparue_met_fin_a_la_liaison()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness(relaunchOnReconnect: false);
        await harness.ConnectAsync(fake);

        fake.Unplug();
        await harness.WaitForStateAsync(CastConnectionState.Connecting);
        fake.Listen();

        await harness.WaitForStateAsync(CastConnectionState.Disconnected);
        Assert.Equal(1, fake.LaunchCount);
        Assert.Empty(harness.Reconnections);
    }

    [Fact]
    public async Task La_reconnexion_abandonne_au_bout_du_delai_fixe()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness(giveUpAfterMs: 300);
        await harness.ConnectAsync(fake);

        fake.Unplug();

        await harness.WaitForStateAsync(CastConnectionState.Error);
        Assert.NotNull(harness.Client.LastError);
        Assert.Empty(harness.Reconnections);
    }

    [Fact]
    public async Task Se_deconnecter_pendant_la_reconnexion_arrete_les_tentatives()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);

        fake.Unplug();
        await harness.WaitForStateAsync(CastConnectionState.Connecting);
        await harness.Client.DisconnectAsync();
        fake.Listen();
        await Task.Delay(500);

        Assert.Equal(CastConnectionState.Disconnected, harness.Client.State);
        Assert.Equal(1, fake.ConnectionCount);
        Assert.Empty(harness.Reconnections);
    }

    [Fact]
    public async Task Quelqu_un_d_autre_prend_la_tele_on_ne_la_lui_reprend_pas()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);

        await fake.CloseApplicationAsync();

        await harness.WaitForStateAsync(CastConnectionState.Disconnected);
        Assert.NotNull(harness.Client.LastError);
        await Task.Delay(400);
        Assert.Equal(CastConnectionState.Disconnected, harness.Client.State);
        Assert.Equal(1, fake.LaunchCount);
        Assert.Equal(1, fake.ConnectionCount);
        Assert.Empty(harness.Reconnections);
        Assert.Equal(CastSendResult.NotConnected, await harness.SendAsync("{}"));
    }

    [Fact]
    public async Task Apres_une_fin_de_session_on_peut_se_reconnecter_a_la_main()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);
        await fake.CloseApplicationAsync();
        await harness.WaitForStateAsync(CastConnectionState.Disconnected);

        Assert.True(await harness.ConnectAsync(fake));

        Assert.Equal(2, fake.LaunchCount);
        Assert.Equal(CastSendResult.Sent, await harness.SendAsync("{}"));
    }
}
