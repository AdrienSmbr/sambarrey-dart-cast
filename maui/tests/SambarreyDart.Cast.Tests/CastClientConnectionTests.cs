using SambarreyDart.Cast.Discovery;
using SambarreyDart.Cast.Protocol;
using SambarreyDart.Cast.Tests.Support;

namespace SambarreyDart.Cast.Tests;

/// <summary>Poignée de main, lancement, rattachement et déconnexion face au faux Chromecast.</summary>
public class CastClientConnectionTests
{
    [Fact]
    public async Task Poignee_de_main_puis_lancement_de_la_page()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();

        Assert.Equal(CastConnectionState.Disconnected, harness.Client.State);
        Assert.True(await harness.ConnectAsync(fake));

        Assert.Equal(CastConnectionState.Connected, harness.Client.State);
        Assert.True(harness.Client.IsConnected);
        Assert.Equal(fake.Device, harness.Client.Device);
        Assert.Null(harness.Client.LastError);
        Assert.Equal(new[] { CastConnectionState.Connecting, CastConnectionState.Connected }, harness.States);

        var application = Assert.Single(fake.Applications);
        Assert.Equal("05B8B88B", application.AppId);
        Assert.Equal(1, fake.LaunchCount);

        // L'ordre exact du protocole : connexion à la plateforme, état, lancement, connexion à la page.
        // Le dernier CONNECT n'a pas d'accusé de réception : on laisse au faux Chromecast le temps de le lire.
        await Wait.UntilAsync(() => fake.ReceivedControl.Count >= 4, "quatre messages de contrôle reçus");
        var control = fake.ReceivedControl;
        Assert.Equal(4, control.Count);
        Assert.All(control, message => Assert.Equal("sender-0", message.SourceId));
        Assert.All(control, message => Assert.Equal(0, message.ProtocolVersion));

        Assert.Equal(CastNamespaces.Connection, control[0].Namespace);
        Assert.Equal("receiver-0", control[0].DestinationId);
        Assert.Equal("{\"type\":\"CONNECT\",\"origin\":{},\"userAgent\":\"SambarreyDart\"}", control[0].PayloadUtf8);

        Assert.Equal(CastNamespaces.Receiver, control[1].Namespace);
        Assert.Equal("receiver-0", control[1].DestinationId);
        Assert.Equal("{\"type\":\"GET_STATUS\",\"requestId\":1}", control[1].PayloadUtf8);

        Assert.Equal(CastNamespaces.Receiver, control[2].Namespace);
        Assert.Equal("{\"type\":\"LAUNCH\",\"appId\":\"05B8B88B\",\"requestId\":2}", control[2].PayloadUtf8);

        Assert.Equal(CastNamespaces.Connection, control[3].Namespace);
        Assert.Equal(application.TransportId, control[3].DestinationId);
        Assert.StartsWith("{\"type\":\"CONNECT\"", control[3].PayloadUtf8);
    }

    [Fact]
    public async Task Envoi_sur_le_canal_prive_apres_le_lancement()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);
        const string json = "{\"type\":\"state\",\"mode\":\"x01\",\"activePlayerName\":\"Équipe 1\"}";

        var result = await harness.Client.SendAsync(CastDefaults.Namespace, json);

        Assert.Equal(CastSendResult.Sent, result);
        await Wait.UntilAsync(() => fake.ApplicationMessages.Count == 1, "message reçu par la page");
        var received = fake.ApplicationMessages[0];
        Assert.Equal("urn:x-cast:com.sambarrey.dart", received.Namespace);
        Assert.Equal("sender-0", received.SourceId);
        Assert.Equal(fake.Applications[0].TransportId, received.TransportId);
        Assert.Equal(json, received.Payload);

        var raw = fake.Received.Last(message => message.Namespace == CastDefaults.Namespace);
        Assert.Equal(CastPayloadType.String, raw.PayloadType);
        Assert.Null(raw.PayloadBinary);
    }

    [Fact]
    public async Task Rattachement_a_la_session_existante_sans_relancer_la_page()
    {
        await using var fake = FakeChromecast.Start();
        var running = fake.PreloadApplication();
        await using var harness = new CastClientHarness();

        Assert.True(await harness.ConnectAsync(fake));

        Assert.Equal(0, fake.LaunchCount);
        Assert.Same(running, Assert.Single(fake.Applications));
        await Wait.UntilAsync(() => fake.ReceivedControl.Count >= 3, "CONNECT vers la page reçu");
        Assert.Equal(3, fake.ReceivedControl.Count);
        Assert.DoesNotContain(fake.ReceivedControl, message => message.PayloadUtf8!.Contains("LAUNCH"));
        Assert.Equal(running.TransportId, fake.ReceivedControl[^1].DestinationId);

        Assert.Equal(CastSendResult.Sent, await harness.SendAsync("{\"type\":\"state\"}"));
        await Wait.UntilAsync(() => fake.ApplicationMessages.Count == 1, "message reçu par la page déjà lancée");
        Assert.Equal(running.TransportId, fake.ApplicationMessages[0].TransportId);
    }

    [Fact]
    public async Task Une_autre_application_sur_la_tele_est_remplacee_par_la_notre()
    {
        await using var fake = FakeChromecast.Start();
        fake.PreloadApplication("CC1AD845");
        await using var harness = new CastClientHarness();

        Assert.True(await harness.ConnectAsync(fake));

        Assert.Equal(1, fake.LaunchCount);
        Assert.Equal("05B8B88B", Assert.Single(fake.Applications).AppId);
    }

    [Fact]
    public async Task Rattachement_seul_ne_lance_rien_si_la_page_ne_tourne_pas()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();

        Assert.False(await harness.ConnectAsync(fake, CastLaunchPolicy.JoinOnly));

        Assert.Equal(CastConnectionState.Disconnected, harness.Client.State);
        Assert.Equal(0, fake.LaunchCount);
        Assert.Empty(fake.Applications);
        Assert.Equal(new[] { CastConnectionState.Connecting, CastConnectionState.Disconnected }, harness.States);
        Assert.Equal(CastSendResult.NotConnected, await harness.SendAsync("{}"));
    }

    [Fact]
    public async Task Rattachement_seul_rejoint_la_page_qui_tourne()
    {
        await using var fake = FakeChromecast.Start();
        fake.PreloadApplication();
        await using var harness = new CastClientHarness();

        Assert.True(await harness.ConnectAsync(fake, CastLaunchPolicy.JoinOnly));

        Assert.Equal(0, fake.LaunchCount);
        Assert.Equal(CastSendResult.Sent, await harness.SendAsync("{}"));
    }

    [Fact]
    public async Task Lancement_refuse_donne_l_etat_erreur_sans_exception()
    {
        await using var fake = FakeChromecast.Start();
        fake.LaunchError = "NOT_FOUND";
        await using var harness = new CastClientHarness();

        Assert.False(await harness.ConnectAsync(fake));

        Assert.Equal(CastConnectionState.Error, harness.Client.State);
        Assert.Contains("NOT_FOUND", harness.Client.LastError);
        Assert.Equal(1, fake.LaunchCount);
        Assert.Equal(new[] { CastConnectionState.Connecting, CastConnectionState.Error }, harness.States);
    }

    [Fact]
    public async Task Lancement_annule_par_l_appareil_est_retente_une_fois()
    {
        await using var fake = FakeChromecast.Start();
        fake.CancelledLaunches = 1;
        await using var harness = new CastClientHarness();

        Assert.True(await harness.ConnectAsync(fake));
        Assert.Equal(2, fake.LaunchCount);

        await using var stubborn = FakeChromecast.Start();
        stubborn.CancelledLaunches = 5;
        await using var second = new CastClientHarness();

        Assert.False(await second.ConnectAsync(stubborn));
        Assert.Equal(2, stubborn.LaunchCount);
        Assert.Equal(CastConnectionState.Error, second.Client.State);
    }

    [Fact]
    public async Task Page_qui_ne_charge_jamais_donne_l_etat_erreur()
    {
        await using var fake = FakeChromecast.Start();
        fake.LaunchDelay = TimeSpan.FromSeconds(30);
        await using var harness = new CastClientHarness(launchTimeoutMs: 200);

        Assert.False(await harness.ConnectAsync(fake));

        Assert.Equal(CastConnectionState.Error, harness.Client.State);
        Assert.NotNull(harness.Client.LastError);
    }

    [Fact]
    public async Task Sans_Chromecast_rien_ne_leve_d_exception_et_rien_n_est_envoye()
    {
        await using var harness = new CastClientHarness();
        var nowhere = CastDevice.FromHost("Télé absente", "127.0.0.1", FakeChromecast.FreePort());

        Assert.Equal(CastSendResult.NotConnected, await harness.SendAsync("{\"type\":\"state\"}"));
        Assert.False(await harness.Client.ConnectAsync(nowhere));

        Assert.Equal(CastConnectionState.Error, harness.Client.State);
        Assert.Contains("injoignable", harness.Client.LastError);
        Assert.Equal(CastSendResult.NotConnected, await harness.SendAsync("{\"type\":\"state\"}"));

        await harness.Client.DisconnectAsync();
        Assert.Equal(CastConnectionState.Disconnected, harness.Client.State);
        Assert.Null(harness.Client.LastError);
    }

    [Fact]
    public async Task Arguments_invalides_ne_levent_pas_d_exception()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();

        Assert.False(await harness.Client.ConnectAsync(null!));
        await harness.ConnectAsync(fake);

        Assert.Equal(CastSendResult.Failed, await harness.Client.SendAsync("", "{}"));
        Assert.Equal(CastSendResult.Failed, await harness.Client.SendAsync(null!, "{}"));
        Assert.Equal(CastSendResult.Failed, await harness.Client.SendAsync(CastDefaults.Namespace, null!));
        Assert.Equal(
            CastSendResult.Cancelled,
            await harness.Client.SendAsync(CastDefaults.Namespace, "{}", new CancellationToken(canceled: true)));
        Assert.Empty(fake.ApplicationMessages);
    }

    [Fact]
    public async Task Se_connecter_deux_fois_au_meme_appareil_ne_rouvre_rien()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();

        Assert.True(await harness.ConnectAsync(fake));
        Assert.True(await harness.ConnectAsync(fake));

        Assert.Equal(1, fake.ConnectionCount);
        Assert.Equal(1, fake.LaunchCount);
        Assert.Equal(new[] { CastConnectionState.Connecting, CastConnectionState.Connected }, harness.States);
    }

    [Fact]
    public async Task Changer_de_tele_eteint_la_page_sur_la_premiere()
    {
        await using var first = FakeChromecast.Start();
        await using var second = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(first);

        Assert.True(await harness.ConnectAsync(second));

        Assert.Equal(1, first.StopCount);
        Assert.Empty(first.Applications);
        Assert.Single(second.Applications);
        Assert.Equal(second.Device, harness.Client.Device);
        Assert.Equal(CastSendResult.Sent, await harness.SendAsync("{}"));
        await Wait.UntilAsync(() => second.ApplicationMessages.Count == 1, "message reçu par la seconde télé");
        Assert.Empty(first.ApplicationMessages);
    }

    [Fact]
    public async Task La_deconnexion_arrete_la_page_avec_le_bon_identifiant_de_session()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);
        var sessionId = fake.Applications[0].SessionId;

        await harness.Client.DisconnectAsync(stopReceiver: true);

        Assert.Equal(CastConnectionState.Disconnected, harness.Client.State);
        Assert.Equal(new[] { sessionId }, fake.StoppedSessions);
        Assert.Empty(fake.Applications);
        var stop = fake.ReceivedControl.Single(message => message.PayloadUtf8!.Contains("\"STOP\""));
        Assert.Equal(CastNamespaces.Receiver, stop.Namespace);
        Assert.Equal("receiver-0", stop.DestinationId);
        Assert.Equal($"{{\"type\":\"STOP\",\"sessionId\":\"{sessionId}\",\"requestId\":3}}", stop.PayloadUtf8);
        Assert.Equal(
            new[] { CastConnectionState.Connecting, CastConnectionState.Connected, CastConnectionState.Disconnected },
            harness.States);
        Assert.Equal(CastSendResult.NotConnected, await harness.SendAsync("{}"));
    }

    [Fact]
    public async Task La_deconnexion_sans_arret_laisse_la_page_affichee()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);
        var transportId = fake.Applications[0].TransportId;

        await harness.Client.DisconnectAsync(stopReceiver: false);

        Assert.Equal(CastConnectionState.Disconnected, harness.Client.State);
        await Wait.UntilAsync(
            () => fake.ReceivedControl.Count(message => message.PayloadUtf8 == "{\"type\":\"CLOSE\"}") == 2,
            "CLOSE vers la page puis vers la plateforme");
        var closes = fake.ReceivedControl.Where(message => message.PayloadUtf8 == "{\"type\":\"CLOSE\"}").ToArray();
        Assert.Equal(new[] { transportId, "receiver-0" }, closes.Select(message => message.DestinationId));
        Assert.Equal(0, fake.StopCount);
        Assert.Single(fake.Applications);
    }

    [Fact]
    public async Task Se_deconnecter_sans_etre_connecte_est_sans_effet()
    {
        await using var harness = new CastClientHarness();

        await harness.Client.DisconnectAsync();
        await harness.Client.DisconnectAsync(stopReceiver: false);

        Assert.Equal(CastConnectionState.Disconnected, harness.Client.State);
        Assert.Empty(harness.States);
    }

    [Fact]
    public async Task Liberer_le_client_laisse_la_page_tourner_et_neutralise_les_appels()
    {
        await using var fake = FakeChromecast.Start();
        var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);

        await harness.Client.DisposeAsync();
        await harness.Client.DisposeAsync();

        Assert.Equal(0, fake.StopCount);
        Assert.Single(fake.Applications);
        Assert.Equal(CastConnectionState.Disconnected, harness.Client.State);
        Assert.False(await harness.ConnectAsync(fake));
        Assert.Equal(CastSendResult.Failed, await harness.SendAsync("{}"));
    }

    [Fact]
    public async Task Connexion_annulee_par_l_appelant_revient_a_deconnecte()
    {
        await using var fake = FakeChromecast.Start();
        fake.LaunchDelay = TimeSpan.FromSeconds(30);
        await using var harness = new CastClientHarness(launchTimeoutMs: 20_000);
        using var cancellation = new CancellationTokenSource();

        var connecting = harness.Client.ConnectAsync(fake.Device, CastLaunchPolicy.LaunchOrJoin, cancellation.Token);
        await Wait.UntilAsync(() => fake.LaunchCount == 1, "lancement demandé");
        cancellation.Cancel();

        Assert.False(await connecting);
        Assert.Equal(CastConnectionState.Disconnected, harness.Client.State);
    }

    [Fact]
    public async Task Se_deconnecter_pendant_une_connexion_l_interrompt()
    {
        await using var fake = FakeChromecast.Start();
        fake.LaunchDelay = TimeSpan.FromSeconds(30);
        await using var harness = new CastClientHarness(launchTimeoutMs: 20_000);

        var connecting = harness.ConnectAsync(fake);
        await Wait.UntilAsync(() => fake.LaunchCount == 1, "lancement demandé");
        await harness.Client.DisconnectAsync();

        Assert.False(await connecting);
        Assert.Equal(CastConnectionState.Disconnected, harness.Client.State);
    }

    [Fact]
    public async Task La_connexion_attend_que_la_page_declare_son_canal()
    {
        await using var fake = FakeChromecast.Start();
        fake.NamespaceDelay = TimeSpan.FromMilliseconds(250);
        await using var harness = new CastClientHarness(namespaceReadyTimeoutMs: 5000);

        Assert.True(await harness.ConnectAsync(fake));

        // Au retour, la page a fini de charger : le premier instantané ne part pas dans le vide.
        Assert.Contains(CastDefaults.Namespace, fake.Applications[0].Namespaces);
        Assert.Equal(CastSendResult.Sent, await harness.SendAsync("{}"));
    }

    [Fact]
    public async Task Une_page_qui_ne_declare_jamais_son_canal_ne_bloque_pas_la_connexion()
    {
        await using var fake = FakeChromecast.Start();
        fake.NamespaceDelay = TimeSpan.FromMilliseconds(-1);
        await using var harness = new CastClientHarness(namespaceReadyTimeoutMs: 150);

        Assert.True(await harness.ConnectAsync(fake));

        Assert.Empty(fake.Applications[0].Namespaces);
        Assert.Equal(CastSendResult.Sent, await harness.SendAsync("{}"));
    }

    [Fact]
    public async Task Rejoindre_une_page_en_cours_de_chargement_n_attend_pas_son_canal()
    {
        await using var fake = FakeChromecast.Start();
        fake.PreloadApplication(withNamespace: false);
        await using var harness = new CastClientHarness(namespaceReadyTimeoutMs: 20_000);

        var started = Environment.TickCount64;
        Assert.True(await harness.ConnectAsync(fake));

        Assert.True(Environment.TickCount64 - started < 10_000, "un rattachement doit être immédiat");
    }

    [Fact]
    public async Task Un_abonne_qui_plante_ne_casse_ni_la_connexion_ni_les_autres_abonnes()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        var notified = 0;
        harness.Client.StateChanged += (_, _) => throw new InvalidOperationException("abonné défaillant");
        harness.Client.StateChanged += (_, _) => Interlocked.Increment(ref notified);

        Assert.True(await harness.ConnectAsync(fake));

        Assert.Equal(2, notified);
        Assert.Equal(CastConnectionState.Connected, harness.Client.State);
    }

    [Fact]
    public async Task Un_abonne_peut_rappeler_le_client_sans_interblocage()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        var seen = new List<CastConnectionState>();
        Task<CastSendResult>? replay = null;
        harness.Client.StateChanged += (sender, args) =>
        {
            seen.Add(((ICastClient)sender!).State);
            if (args.NewState == CastConnectionState.Connected)
            {
                // L'app rejoue son dernier état dès que la télé arrive.
                replay = harness.Client.SendAsync(CastDefaults.Namespace, "{\"type\":\"state\"}");
            }
        };

        Assert.True(await harness.ConnectAsync(fake));

        Assert.NotNull(replay);
        Assert.Equal(CastSendResult.Sent, await replay);
        Assert.Equal(new[] { CastConnectionState.Connecting, CastConnectionState.Connected }, seen);
    }

    [Fact]
    public async Task Les_messages_de_la_page_remontent_a_l_app()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);

        await fake.SendFromApplicationAsync(CastDefaults.Namespace, "{\"type\":\"ready\"}");

        await Wait.UntilAsync(() => harness.Messages.Count == 1, "message de la page reçu");
        Assert.Equal(CastDefaults.Namespace, harness.Messages[0].Namespace);
        Assert.Equal("{\"type\":\"ready\"}", harness.Messages[0].Payload);
    }
}
