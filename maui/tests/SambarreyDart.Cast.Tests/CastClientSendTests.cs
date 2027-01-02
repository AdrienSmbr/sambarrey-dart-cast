using SambarreyDart.Cast.Tests.Support;

namespace SambarreyDart.Cast.Tests;

/// <summary>Ordre des envois et écrasement des états en attente.</summary>
public class CastClientSendTests
{
    [Fact]
    public async Task Les_envois_arrivent_dans_l_ordre_et_le_dernier_arrive_toujours()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);
        const int count = 400;

        // Une rafale sans attendre : la partie produit des états plus vite que le réseau ne les écoule.
        var sends = new Task<CastSendResult>[count];
        for (var i = 0; i < count; i++) sends[i] = harness.SendAsync($"{{\"n\":{i}}}");
        var results = await Task.WhenAll(sends);

        var sentCount = results.Count(result => result == CastSendResult.Sent);
        await Wait.UntilAsync(() => fake.ApplicationMessages.Count == sentCount, "tous les messages partis sont arrivés");
        var received = fake.ApplicationMessages.Select(message => Number(message.Payload)).ToArray();

        // Jamais un état ancien après un plus récent.
        Assert.Equal(received.Order(), received);
        Assert.Equal(received.Distinct().Count(), received.Length);
        // Le dernier état produit est celui que la télé affiche à la fin.
        Assert.Equal(count - 1, received[^1]);
        Assert.Equal(CastSendResult.Sent, results[^1]);
        // Chaque envoi est soit parti, soit remplacé par un plus récent, et les deux listes concordent.
        Assert.All(results, result => Assert.True(result is CastSendResult.Sent or CastSendResult.Superseded));
        var sentIndexes = Enumerable.Range(0, count).Where(i => results[i] == CastSendResult.Sent).ToArray();
        Assert.Equal(sentIndexes, received);
    }

    [Fact]
    public async Task Quand_plusieurs_etats_attendent_seul_le_dernier_part()
    {
        var firstWriteReached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness(beforeSend: async () =>
        {
            // La première écriture reste bloquée, comme sur un Wi-Fi engorgé.
            if (Interlocked.Increment(ref calls) != 1) return;
            firstWriteReached.SetResult();
            await release.Task;
        });
        await harness.ConnectAsync(fake);

        var first = harness.SendAsync("{\"n\":1}");
        await firstWriteReached.Task;
        var second = harness.SendAsync("{\"n\":2}");
        var third = harness.SendAsync("{\"n\":3}");
        var fourth = harness.SendAsync("{\"n\":4}");

        // Les états remplacés le savent tout de suite, sans attendre le réseau.
        Assert.Equal(CastSendResult.Superseded, await second);
        Assert.Equal(CastSendResult.Superseded, await third);
        Assert.False(first.IsCompleted);
        Assert.False(fourth.IsCompleted);

        release.SetResult();

        Assert.Equal(CastSendResult.Sent, await first);
        Assert.Equal(CastSendResult.Sent, await fourth);
        await Wait.UntilAsync(() => fake.ApplicationMessages.Count == 2, "deux messages reçus");
        Assert.Equal(new[] { "{\"n\":1}", "{\"n\":4}" }, fake.ApplicationMessages.Select(message => message.Payload));
    }

    [Fact]
    public async Task L_ecrasement_ne_joue_qu_au_sein_d_un_meme_canal()
    {
        const string other = "urn:x-cast:com.sambarrey.autre";
        var firstWriteReached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness(beforeSend: async () =>
        {
            if (Interlocked.Increment(ref calls) != 1) return;
            firstWriteReached.SetResult();
            await release.Task;
        });
        await harness.ConnectAsync(fake);

        var first = harness.SendAsync("{\"n\":1}");
        await firstWriteReached.Task;
        var second = harness.SendAsync("{\"n\":2}");
        var onOtherChannel = harness.Client.SendAsync(other, "{\"autre\":true}");
        var third = harness.SendAsync("{\"n\":3}");
        release.SetResult();

        Assert.Equal(CastSendResult.Sent, await first);
        Assert.Equal(CastSendResult.Superseded, await second);
        Assert.Equal(CastSendResult.Sent, await onOtherChannel);
        Assert.Equal(CastSendResult.Sent, await third);
        await Wait.UntilAsync(() => fake.ApplicationMessages.Count == 3, "trois messages reçus");
        Assert.Equal(
            new[] { "{\"n\":1}", "{\"autre\":true}", "{\"n\":3}" },
            fake.ApplicationMessages.Select(message => message.Payload));
        Assert.Equal(other, fake.ApplicationMessages[1].Namespace);
    }

    [Fact]
    public async Task Un_etat_en_attente_au_moment_d_une_deconnexion_n_est_pas_envoye()
    {
        var firstWriteReached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness(beforeSend: async () =>
        {
            if (Interlocked.Increment(ref calls) != 1) return;
            firstWriteReached.SetResult();
            await release.Task;
        });
        await harness.ConnectAsync(fake);

        var first = harness.SendAsync("{\"n\":1}");
        await firstWriteReached.Task;
        var second = harness.SendAsync("{\"n\":2}");
        await harness.Client.DisconnectAsync();
        release.SetResult();

        Assert.Equal(CastSendResult.NotConnected, await first);
        Assert.Equal(CastSendResult.NotConnected, await second);
        Assert.Empty(fake.ApplicationMessages);
    }

    [Fact]
    public async Task L_attente_d_un_envoi_peut_etre_annulee_sans_exception()
    {
        var firstWriteReached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness(beforeSend: async () =>
        {
            firstWriteReached.TrySetResult();
            await release.Task;
        });
        await harness.ConnectAsync(fake);
        using var cancellation = new CancellationTokenSource();

        var send = harness.Client.SendAsync(CastDefaults.Namespace, "{\"n\":1}", cancellation.Token);
        await firstWriteReached.Task;
        cancellation.Cancel();

        Assert.Equal(CastSendResult.Cancelled, await send);
        release.SetResult();
    }

    [Fact]
    public async Task Un_message_trop_grand_est_refuse_sans_abimer_la_liaison()
    {
        await using var fake = FakeChromecast.Start();
        await using var harness = new CastClientHarness();
        await harness.ConnectAsync(fake);
        var huge = "{\"x\":\"" + new string('a', 70_000) + "\"}";
        var large = "{\"x\":\"" + new string('é', 30_000) + "\"}";

        Assert.Equal(CastSendResult.TooLarge, await harness.SendAsync(huge));
        Assert.Equal(CastSendResult.Sent, await harness.SendAsync(large));

        await Wait.UntilAsync(() => fake.ApplicationMessages.Count == 1, "grand message reçu");
        Assert.Equal(large, fake.ApplicationMessages[0].Payload);
        Assert.Equal(CastConnectionState.Connected, harness.Client.State);
        Assert.Equal(1, fake.ConnectionCount);
    }

    private static int Number(string payload) => int.Parse(payload.AsSpan(5, payload.Length - 6));
}
