using System.Text.Json;

namespace SambarreyDart.Cloud.Http;

/// <summary>
/// Envoi d'une requête REST avec délai maximal. Une panne de transport (pas de réseau, DNS, délai
/// dépassé) n'est pas une exception mais une réponse « non joint » : c'est le cas normal d'une
/// tablette sans Wi-Fi. Seule l'annulation demandée par l'appelant remonte.
/// </summary>
internal static class RestClient
{
    public static async Task<HttpReply> SendAsync(
        HttpClient http,
        HttpRequestMessage request,
        TimeSpan timeout,
        CancellationToken ct)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutSource.CancelAfter(timeout);
        try
        {
            using var response = await http
                .SendAsync(request, HttpCompletionOption.ResponseContentRead, timeoutSource.Token)
                .ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(timeoutSource.Token).ConfigureAwait(false);
            return new HttpReply(true, (int)response.StatusCode, body, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            // Notre délai, ou celui du HttpClient lui-même.
            return HttpReply.Unreachable("Délai dépassé.");
        }
        catch (Exception e) when (e is HttpRequestException or IOException or System.Net.Sockets.SocketException)
        {
            return HttpReply.Unreachable(e.Message);
        }
    }

    /// <summary>
    /// Résume une réponse d'erreur des API Google (<c>{"error":{"code","message","status"}}</c>)
    /// en une ligne lisible ; à défaut, le code HTTP seul.
    /// </summary>
    public static string DescribeError(HttpReply reply)
    {
        var message = ErrorMessage(reply.Body);
        return message is null ? $"HTTP {reply.StatusCode}" : $"HTTP {reply.StatusCode} : {message}";
    }

    /// <summary>Le champ <c>error.message</c> d'une réponse d'erreur Google, s'il existe.</summary>
    public static string? ErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("message", out var message)
                && message.ValueKind == JsonValueKind.String)
            {
                return message.GetString();
            }
        }
        catch (JsonException)
        {
            // Corps non JSON (page d'erreur d'un proxy, portail captif...) : le code HTTP suffira.
        }

        return null;
    }
}
