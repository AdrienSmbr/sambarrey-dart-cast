using System.Net;
using System.Net.Sockets;

namespace SambarreyDart.Cast.Discovery.Mdns;

/// <summary>
/// Assemble les enregistrements mDNS en appareils Cast.
///
/// Un appareil est décrit par quatre enregistrements : le PTR donne le nom de
/// l'instance, le SRV son nom d'hôte et son port, le TXT ses attributs (nom
/// convivial, modèle, identifiant) et le A son adresse. Ils arrivent le plus
/// souvent dans un seul paquet, mais rien ne le garantit : on les accumule.
/// </summary>
internal sealed class MdnsCastDeviceResolver
{
    /// <summary>Service annoncé par tous les appareils Cast.</summary>
    public const string ServiceName = "_googlecast._tcp.local";

    private const string ServiceSuffix = "." + ServiceName;

    private readonly Dictionary<string, Instance> _instances = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IPAddress> _addresses = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _order = new();

    /// <summary>Ajoute les enregistrements d'un paquet reçu de <paramref name="source"/>.</summary>
    public void Add(DnsMessage message, IPAddress? source)
    {
        foreach (var record in message.Records)
        {
            // Durée de vie nulle : l'appareil annonce qu'il quitte le réseau (RFC 6762, 10.1).
            if (record.Ttl == 0) continue;

            var name = Normalize(record.Name);
            switch (record.Type)
            {
                case DnsRecordType.Ptr when IsService(name) && record.Target is not null:
                    GetInstance(Normalize(record.Target), source);
                    break;

                case DnsRecordType.Srv when IsInstance(name) && record.Target is not null:
                    var withService = GetInstance(name, source);
                    withService.Host = Normalize(record.Target);
                    withService.Port = record.Port;
                    break;

                case DnsRecordType.Txt when IsInstance(name) && record.Text is not null:
                    GetInstance(name, source).Text = record.Text;
                    break;

                case DnsRecordType.A when record.Address is not null:
                    _addresses[name] = record.Address;
                    break;
            }
        }
    }

    /// <summary>
    /// Les appareils connus à cet instant, dans l'ordre de leur découverte.
    /// </summary>
    /// <param name="includePartial">
    /// Inclure aussi les appareils dont le TXT ou le SRV n'est pas arrivé : ils n'ont
    /// alors que le nom de leur instance, ou le port habituel. Utile en toute fin de
    /// recherche ; plus tôt, un groupe serait retenu avec un mauvais port.
    /// </param>
    public IReadOnlyList<CastDevice> Resolve(bool includePartial = false)
    {
        var devices = new List<CastDevice>();
        foreach (var key in _order)
        {
            var instance = _instances[key];
            var isComplete = instance.Text is not null && instance.Host is not null;
            var isUsable = instance.Text is not null || instance.Host is not null;
            if (includePartial ? !isUsable : !isComplete) continue;

            // L'adresse annoncée d'abord ; à défaut, celle d'où vient la réponse.
            IPAddress? address = null;
            if (instance.Host is not null) _addresses.TryGetValue(instance.Host, out address);
            address ??= instance.Source;
            if (address is null) continue;

            var label = key.EndsWith(ServiceSuffix, StringComparison.OrdinalIgnoreCase)
                ? instance.DisplayName[..^ServiceSuffix.Length]
                : instance.DisplayName;

            string? friendlyName = null;
            string? model = null;
            string? id = null;
            if (instance.Text is { } text)
            {
                text.TryGetValue("fn", out friendlyName);
                text.TryGetValue("md", out model);
                text.TryGetValue("id", out id);
            }

            devices.Add(new CastDevice(
                string.IsNullOrEmpty(id) ? label : id,
                string.IsNullOrEmpty(friendlyName) ? label : friendlyName,
                address.ToString(),
                instance.Port is > 0 and <= 65535 ? instance.Port : CastDefaults.Port,
                string.IsNullOrEmpty(model) ? null : model));
        }

        return devices;
    }

    private static string Normalize(string name) => name.TrimEnd('.');

    private static bool IsService(string name) => string.Equals(name, ServiceName, StringComparison.OrdinalIgnoreCase);

    private static bool IsInstance(string name) => name.EndsWith(ServiceSuffix, StringComparison.OrdinalIgnoreCase);

    private Instance GetInstance(string name, IPAddress? source)
    {
        if (!_instances.TryGetValue(name, out var instance))
        {
            instance = new Instance(name);
            _instances[name] = instance;
            _order.Add(name);
        }

        if (instance.Source is null && source is { AddressFamily: AddressFamily.InterNetwork })
        {
            instance.Source = source;
        }

        return instance;
    }

    private sealed class Instance
    {
        public Instance(string displayName) => DisplayName = displayName;

        /// <summary>Nom complet de l'instance, avec sa casse d'origine.</summary>
        public string DisplayName { get; }

        public string? Host { get; set; }

        public int Port { get; set; }

        public IReadOnlyDictionary<string, string>? Text { get; set; }

        /// <summary>Adresse d'où est venue la première réponse qui mentionne l'instance.</summary>
        public IPAddress? Source { get; set; }
    }
}
