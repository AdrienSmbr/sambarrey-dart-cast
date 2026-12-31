using System.Buffers;
using System.Text;
using System.Text.Json;

namespace SambarreyDart.Cast.Protocol;

/// <summary>
/// Fabrication et lecture des messages JSON des canaux de contrôle.
///
/// Tout passe par <see cref="Utf8JsonWriter"/> et <see cref="JsonDocument"/> : pas de
/// sérialisation par réflexion, iOS étant compilé à l'avance.
/// </summary>
internal static class CastPayloads
{
    public const string TypeConnect = "CONNECT";
    public const string TypeClose = "CLOSE";
    public const string TypePing = "PING";
    public const string TypePong = "PONG";
    public const string TypeGetStatus = "GET_STATUS";
    public const string TypeLaunch = "LAUNCH";
    public const string TypeStop = "STOP";
    public const string TypeReceiverStatus = "RECEIVER_STATUS";
    public const string TypeLaunchError = "LAUNCH_ERROR";
    public const string TypeInvalidRequest = "INVALID_REQUEST";

    /// <summary>Raison d'un LAUNCH_ERROR passager : le lancement mérite d'être retenté une fois.</summary>
    public const string ReasonCancelled = "CANCELLED";

    public const string Ping = "{\"type\":\"PING\"}";
    public const string Pong = "{\"type\":\"PONG\"}";
    public const string Close = "{\"type\":\"CLOSE\"}";

    /// <summary>Ouverture d'une connexion virtuelle vers la plateforme ou vers une application.</summary>
    public static string Connect(string userAgent) => Write(writer =>
    {
        writer.WriteString("type", TypeConnect);
        writer.WriteStartObject("origin");
        writer.WriteEndObject();
        writer.WriteString("userAgent", userAgent);
    });

    public static string GetStatus(int requestId) => Write(writer =>
    {
        writer.WriteString("type", TypeGetStatus);
        writer.WriteNumber("requestId", requestId);
    });

    public static string Launch(string appId, int requestId) => Write(writer =>
    {
        writer.WriteString("type", TypeLaunch);
        writer.WriteString("appId", appId);
        writer.WriteNumber("requestId", requestId);
    });

    public static string Stop(string sessionId, int requestId) => Write(writer =>
    {
        writer.WriteString("type", TypeStop);
        writer.WriteString("sessionId", sessionId);
        writer.WriteNumber("requestId", requestId);
    });

    /// <summary>
    /// Lit un message de contrôle. Renvoie <c>null</c> si ce n'est pas un objet JSON
    /// portant un champ <c>type</c> : un message illisible est ignoré, pas fatal.
    /// </summary>
    public static ControlMessage? ParseControl(string? payload)
    {
        if (string.IsNullOrEmpty(payload)) return null;

        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!root.TryGetProperty("type", out var typeElement) || typeElement.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            int? requestId = null;
            if (root.TryGetProperty("requestId", out var requestElement)
                && requestElement.ValueKind == JsonValueKind.Number
                && requestElement.TryGetInt32(out var id))
            {
                requestId = id;
            }

            var type = typeElement.GetString() ?? "";
            ReceiverStatus? status = null;
            if (type == TypeReceiverStatus)
            {
                status = root.TryGetProperty("status", out var statusElement)
                    ? ParseStatus(statusElement)
                    : ReceiverStatus.Empty;
            }

            return new ControlMessage(type, requestId, status, GetString(root, "reason"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ReceiverStatus ParseStatus(JsonElement status)
    {
        if (status.ValueKind != JsonValueKind.Object
            || !status.TryGetProperty("applications", out var applications)
            || applications.ValueKind != JsonValueKind.Array)
        {
            return ReceiverStatus.Empty;
        }

        var result = new List<ReceiverApplication>();
        foreach (var application in applications.EnumerateArray())
        {
            if (application.ValueKind != JsonValueKind.Object) continue;

            var namespaces = new List<string>();
            if (application.TryGetProperty("namespaces", out var namespacesElement)
                && namespacesElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in namespacesElement.EnumerateArray())
                {
                    var name = entry.ValueKind == JsonValueKind.Object ? GetString(entry, "name") : null;
                    if (!string.IsNullOrEmpty(name)) namespaces.Add(name);
                }
            }

            result.Add(new ReceiverApplication(
                GetString(application, "appId") ?? "",
                GetString(application, "sessionId") ?? "",
                GetString(application, "transportId") ?? "",
                GetString(application, "displayName") ?? "",
                namespaces));
        }

        return new ReceiverStatus(result);
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string Write(Action<Utf8JsonWriter> body)
    {
        var buffer = new ArrayBufferWriter<byte>(128);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            body(writer);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}
