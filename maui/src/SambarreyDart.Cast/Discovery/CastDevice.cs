using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;

namespace SambarreyDart.Cast.Discovery;

/// <summary>
/// Un appareil Cast du réseau local : ce qu'il faut pour l'afficher dans la liste
/// et pour s'y connecter.
/// </summary>
/// <param name="Id">Identifiant stable de l'appareil (TXT <c>id</c>), ou identifiant fabriqué pour une saisie manuelle.</param>
/// <param name="Name">Nom convivial (TXT <c>fn</c>), celui que la personne a donné à sa télé.</param>
/// <param name="Host">Adresse IP ou nom d'hôte.</param>
/// <param name="Port">Port du protocole Cast, 8009 sauf pour les groupes.</param>
/// <param name="Model">Modèle (TXT <c>md</c>), par exemple « Chromecast ».</param>
public sealed record CastDevice(string Id, string Name, string Host, int Port = CastDefaults.Port, string? Model = null)
{
    private const string ManualPrefix = "manual:";

    /// <summary><c>true</c> si l'appareil vient d'une saisie manuelle et non de la découverte.</summary>
    public bool IsManual => Id.StartsWith(ManualPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Appareil désigné à la main par son adresse, pour les réseaux où la découverte
    /// ne passe pas (Wi-Fi qui filtre la multidiffusion).
    /// </summary>
    public static CastDevice FromHost(string name, string host, int port = CastDefaults.Port)
    {
        var trimmedHost = (host ?? "").Trim();
        var trimmedName = (name ?? "").Trim();
        var effectivePort = port is > 0 and <= 65535 ? port : CastDefaults.Port;
        return new CastDevice(
            $"{ManualPrefix}{trimmedHost.ToLowerInvariant()}:{effectivePort}",
            trimmedName.Length > 0 ? trimmedName : trimmedHost,
            trimmedHost,
            effectivePort);
    }

    /// <summary>
    /// Met l'appareil sous forme de chaîne, pour le mémoriser dans les préférences
    /// et le retrouver au prochain lancement.
    /// </summary>
    public string Serialize()
    {
        var buffer = new ArrayBufferWriter<byte>(128);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("id", Id);
            writer.WriteString("name", Name);
            writer.WriteString("host", Host);
            writer.WriteNumber("port", Port);
            if (Model is not null) writer.WriteString("model", Model);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>
    /// Relit un appareil mémorisé par <see cref="Serialize"/>. Une chaîne absente ou
    /// abîmée donne <c>false</c>, jamais une exception.
    /// </summary>
    public static bool TryDeserialize(string? serialized, [NotNullWhen(true)] out CastDevice? device)
    {
        device = null;
        if (string.IsNullOrWhiteSpace(serialized)) return false;

        try
        {
            using var document = JsonDocument.Parse(serialized);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return false;

            var host = GetString(root, "host");
            if (string.IsNullOrWhiteSpace(host)) return false;

            var port = CastDefaults.Port;
            if (root.TryGetProperty("port", out var portElement)
                && portElement.ValueKind == JsonValueKind.Number
                && portElement.TryGetInt32(out var parsedPort)
                && parsedPort is > 0 and <= 65535)
            {
                port = parsedPort;
            }

            var name = GetString(root, "name");
            var id = GetString(root, "id");
            device = new CastDevice(
                string.IsNullOrEmpty(id) ? $"{ManualPrefix}{host.ToLowerInvariant()}:{port}" : id,
                string.IsNullOrEmpty(name) ? host : name,
                host,
                port,
                GetString(root, "model"));
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
