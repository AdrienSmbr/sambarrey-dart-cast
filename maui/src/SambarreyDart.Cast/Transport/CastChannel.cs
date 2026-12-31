using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using SambarreyDart.Cast.Protocol;

namespace SambarreyDart.Cast.Transport;

/// <summary>
/// Connexion TLS vers le port Cast d'un appareil : lecture et écriture de trames.
///
/// Le Chromecast présente un certificat auto-signé propre à chaque appareil : il
/// n'y a aucune autorité à vérifier, on l'accepte tel quel comme le font tous les
/// émetteurs Cast.
/// </summary>
internal sealed class CastChannel : IDisposable
{
    private readonly TcpClient _tcp;
    private readonly SslStream _stream;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private int _disposed;

    private CastChannel(TcpClient tcp, SslStream stream)
    {
        _tcp = tcp;
        _stream = stream;
    }

    /// <summary>Ouvre la connexion TCP puis termine la poignée de main TLS, le tout dans le délai imparti.</summary>
    public static async Task<CastChannel> OpenAsync(
        string host,
        int port,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        var tcp = new TcpClient();
        try
        {
            await tcp.ConnectAsync(host, port, timeoutSource.Token).ConfigureAwait(false);
            // Les messages sont petits et doivent partir tout de suite : pas de regroupement de Nagle.
            tcp.NoDelay = true;

            var stream = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false);
            var tlsOptions = new SslClientAuthenticationOptions
            {
                TargetHost = host,
                RemoteCertificateValidationCallback = static (_, _, _, _) => true,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
            };
            await stream.AuthenticateAsClientAsync(tlsOptions, timeoutSource.Token).ConfigureAwait(false);
            return new CastChannel(tcp, stream);
        }
        catch
        {
            tcp.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Écrit un message. Les écritures sont mises en file : deux trames ne peuvent
    /// pas s'entrelacer. Après une écriture annulée ou en échec le flux TLS n'est
    /// plus utilisable, l'appelant doit fermer la connexion.
    /// </summary>
    public async Task SendAsync(CastMessage message, CancellationToken cancellationToken)
    {
        // Construite avant de prendre le verrou : un message trop grand est refusé sans toucher au flux.
        var frame = CastFraming.Frame(message);
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _stream.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
            await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>Lit le message suivant ; <c>null</c> si l'appareil a fermé la connexion.</summary>
    public Task<CastMessage?> ReceiveAsync(CancellationToken cancellationToken) =>
        CastFraming.ReadAsync(_stream, cancellationToken);

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

        try
        {
            // Laisse partir ce qui est déjà écrit (CLOSE, STOP) avant de fermer.
            _tcp.Client?.Shutdown(SocketShutdown.Send);
        }
        catch (Exception)
        {
            // Connexion déjà tombée : rien à vider.
        }

        try
        {
            _stream.Dispose();
        }
        catch (Exception)
        {
            // Fermeture au mieux.
        }

        _tcp.Dispose();
    }
}
