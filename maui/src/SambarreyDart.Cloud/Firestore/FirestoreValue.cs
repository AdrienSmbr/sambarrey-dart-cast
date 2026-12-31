using System.Buffers;
using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SambarreyDart.Cloud.Firestore;

/// <summary>
/// Conversion entre un graphe .NET simple et le JSON typé de l'API REST Firestore, où chaque
/// valeur est enveloppée dans un objet qui porte son type (<c>{"integerValue":"12"}</c>,
/// <c>{"mapValue":{"fields":{...}}}</c>...).
///
/// Écrit à la main avec <see cref="Utf8JsonWriter"/> et <see cref="JsonElement"/>, sans
/// réflexion : iOS est compilé AOT et l'iPad mini 2 n'a pas de marge pour un sérialiseur générique.
///
/// Types acceptés à l'écriture : <c>null</c>, <see cref="string"/>, <see cref="bool"/>, les
/// entiers (écrits en <c>integerValue</c>, sous forme de chaîne comme l'exige Firestore),
/// <see cref="float"/>/<see cref="double"/>/<see cref="decimal"/> (<c>doubleValue</c>),
/// <see cref="DateTimeOffset"/>/<see cref="DateTime"/> (<c>timestampValue</c>), les dictionnaires
/// à clés <see cref="string"/> (<c>mapValue</c>) et les listes (<c>arrayValue</c>).
/// La lecture renvoie <see cref="long"/> pour les entiers, <see cref="double"/> pour les
/// décimaux, <see cref="DateTimeOffset"/> pour les horodatages,
/// <c>IReadOnlyList&lt;object?&gt;</c> et <c>IReadOnlyDictionary&lt;string, object?&gt;</c>.
/// </summary>
public static class FirestoreValue
{
    /// <summary>Écrit <paramref name="value"/> sous sa forme typée Firestore.</summary>
    /// <exception cref="NotSupportedException">Le type de la valeur n'a pas d'équivalent Firestore simple.</exception>
    public static void Write(Utf8JsonWriter writer, object? value)
    {
        ArgumentNullException.ThrowIfNull(writer);

        writer.WriteStartObject();
        switch (value)
        {
            case null:
                writer.WriteNull("nullValue");
                break;
            case string text:
                writer.WriteString("stringValue", text);
                break;
            case bool flag:
                writer.WriteBoolean("booleanValue", flag);
                break;

            // Firestore transporte ses entiers 64 bits en chaîne : un nombre JSON perdrait de la
            // précision au-delà de 2^53 dans un navigateur.
            case long number:
                WriteInteger(writer, number);
                break;
            case int number:
                WriteInteger(writer, number);
                break;
            case short number:
                WriteInteger(writer, number);
                break;
            case byte number:
                WriteInteger(writer, number);
                break;
            case sbyte number:
                WriteInteger(writer, number);
                break;
            case ushort number:
                WriteInteger(writer, number);
                break;
            case uint number:
                WriteInteger(writer, number);
                break;
            case ulong number when number <= long.MaxValue:
                WriteInteger(writer, (long)number);
                break;

            case double number:
                WriteDouble(writer, number);
                break;
            // Élargissement simple précision vers double, comme le faisait l'ancienne app avec
            // ses Float Kotlin (67.3077f est publié 67.30769348144531).
            case float number:
                WriteDouble(writer, number);
                break;
            case decimal number:
                WriteDouble(writer, (double)number);
                break;

            case DateTimeOffset instant:
                writer.WriteString("timestampValue", FormatTimestamp(instant));
                break;
            case DateTime instant:
                writer.WriteString("timestampValue", FormatTimestamp(new DateTimeOffset(instant.ToUniversalTime())));
                break;

            case IReadOnlyDictionary<string, object?> map:
                writer.WritePropertyName("mapValue");
                WriteFields(writer, map);
                break;
            case IEnumerable<KeyValuePair<string, object?>> pairs:
                writer.WritePropertyName("mapValue");
                WriteFields(writer, pairs);
                break;
            // Dictionnaires à valeurs typées (Dictionary<string, long>...) : pas de covariance
            // possible, on passe par l'interface non générique.
            case IDictionary dictionary:
                writer.WritePropertyName("mapValue");
                WriteFields(writer, dictionary);
                break;

            case IReadOnlyList<object?> list:
                writer.WritePropertyName("arrayValue");
                writer.WriteStartObject();
                writer.WriteStartArray("values");
                for (var i = 0; i < list.Count; i++)
                {
                    Write(writer, list[i]);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
                break;
            // Listes de types valeur (List<int>...) et autres séquences.
            case IEnumerable sequence:
                writer.WritePropertyName("arrayValue");
                writer.WriteStartObject();
                writer.WriteStartArray("values");
                foreach (var item in sequence)
                {
                    Write(writer, item);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
                break;

            default:
                throw new NotSupportedException(
                    $"Type {value.GetType().Name} non convertible en valeur Firestore.");
        }

        writer.WriteEndObject();
    }

    /// <summary>
    /// Écrit l'objet <c>{"fields":{...}}</c> d'un document ou d'une map : une entrée typée par clé,
    /// dans l'ordre d'énumération du dictionnaire.
    /// </summary>
    public static void WriteFields(Utf8JsonWriter writer, IEnumerable<KeyValuePair<string, object?>> fields)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(fields);

        writer.WriteStartObject();
        writer.WriteStartObject("fields");
        foreach (var (key, value) in fields)
        {
            writer.WritePropertyName(key);
            Write(writer, value);
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    /// <summary>La valeur typée Firestore de <paramref name="value"/>, en texte JSON.</summary>
    public static string ToJson(object? value)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            Write(writer, value);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>
    /// Lit une valeur typée Firestore. Un type inconnu ou une forme inattendue donne <c>null</c>
    /// plutôt qu'une exception : le document vient du réseau.
    /// </summary>
    public static object? Read(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in element.EnumerateObject())
        {
            var content = property.Value;
            switch (property.Name)
            {
                case "nullValue":
                    return null;
                case "stringValue":
                case "referenceValue":
                case "bytesValue":
                    return content.ValueKind == JsonValueKind.String ? content.GetString() : null;
                case "booleanValue":
                    return content.ValueKind switch
                    {
                        JsonValueKind.True => true,
                        JsonValueKind.False => false,
                        _ => null,
                    };
                case "integerValue":
                    return ReadInteger(content);
                case "doubleValue":
                    return ReadDouble(content);
                case "timestampValue":
                    return ReadTimestamp(content);
                case "arrayValue":
                    return ReadArray(content);
                case "mapValue":
                    return content.ValueKind == JsonValueKind.Object && content.TryGetProperty("fields", out var fields)
                        ? ReadFields(fields)
                        : new Dictionary<string, object?>();
                case "geoPointValue":
                    return ReadGeoPoint(content);
            }
        }

        return null;
    }

    /// <summary>
    /// Lit l'objet <c>fields</c> d'un document ou d'une map en dictionnaire simple, dans l'ordre
    /// des clés reçues. Un <c>fields</c> absent ou mal formé donne un dictionnaire vide.
    /// </summary>
    public static IReadOnlyDictionary<string, object?> ReadFields(JsonElement fields)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (fields.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        foreach (var property in fields.EnumerateObject())
        {
            result[property.Name] = Read(property.Value);
        }

        return result;
    }

    /// <summary>Lit une valeur typée Firestore depuis son texte JSON.</summary>
    /// <exception cref="JsonException">Le texte n'est pas du JSON.</exception>
    public static object? FromJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        return Read(document.RootElement);
    }

    private static void WriteFields(Utf8JsonWriter writer, IDictionary dictionary)
    {
        writer.WriteStartObject();
        writer.WriteStartObject("fields");
        foreach (DictionaryEntry entry in dictionary)
        {
            if (entry.Key is not string key)
            {
                throw new NotSupportedException("Une map Firestore n'accepte que des clés de type chaîne.");
            }

            writer.WritePropertyName(key);
            Write(writer, entry.Value);
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteInteger(Utf8JsonWriter writer, long number) =>
        writer.WriteString("integerValue", number.ToString(CultureInfo.InvariantCulture));

    private static void WriteDouble(Utf8JsonWriter writer, double number)
    {
        // JSON n'a pas de littéral pour ces trois valeurs : Firestore les attend en chaîne.
        if (double.IsNaN(number))
        {
            writer.WriteString("doubleValue", "NaN");
        }
        else if (double.IsPositiveInfinity(number))
        {
            writer.WriteString("doubleValue", "Infinity");
        }
        else if (double.IsNegativeInfinity(number))
        {
            writer.WriteString("doubleValue", "-Infinity");
        }
        else
        {
            // Un double entier (100.0) sort "100" : c'est la clé doubleValue qui porte le type,
            // et Firestore le renvoie d'ailleurs sous cette forme.
            writer.WriteNumber("doubleValue", number);
        }
    }

    private static string FormatTimestamp(DateTimeOffset instant) =>
        instant.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture);

    private static object? ReadInteger(JsonElement content)
    {
        if (content.ValueKind == JsonValueKind.String
            && long.TryParse(content.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        if (content.ValueKind == JsonValueKind.Number && content.TryGetInt64(out var number))
        {
            return number;
        }

        return null;
    }

    private static object? ReadDouble(JsonElement content)
    {
        if (content.ValueKind == JsonValueKind.Number && content.TryGetDouble(out var number))
        {
            return number;
        }

        if (content.ValueKind == JsonValueKind.String)
        {
            return content.GetString() switch
            {
                "NaN" => double.NaN,
                "Infinity" => double.PositiveInfinity,
                "-Infinity" => double.NegativeInfinity,
                var text when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) => parsed,
                _ => null,
            };
        }

        return null;
    }

    private static object? ReadTimestamp(JsonElement content)
    {
        if (content.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = content.GetString();
        return TryParseTimestamp(text, out var instant) ? instant : text;
    }

    /// <summary>
    /// Lit un horodatage RFC 3339 de Firestore (<c>2026-09-05T21:55:45.205Z</c>, jusqu'à neuf
    /// décimales de seconde).
    /// </summary>
    internal static bool TryParseTimestamp(string? text, out DateTimeOffset instant) =>
        DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out instant);

    private static IReadOnlyList<object?> ReadArray(JsonElement content)
    {
        // Une liste vide revient sans "values" du tout : {"arrayValue":{}}.
        if (content.ValueKind != JsonValueKind.Object
            || !content.TryGetProperty("values", out var values)
            || values.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<object?>();
        }

        var result = new List<object?>(values.GetArrayLength());
        foreach (var item in values.EnumerateArray())
        {
            result.Add(Read(item));
        }

        return result;
    }

    private static IReadOnlyDictionary<string, object?> ReadGeoPoint(JsonElement content)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (content.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in content.EnumerateObject())
            {
                result[property.Name] = property.Value.ValueKind == JsonValueKind.Number
                    && property.Value.TryGetDouble(out var coordinate)
                    ? coordinate
                    : null;
            }
        }

        return result;
    }
}
