using System.Buffers;
using System.Text;
using System.Text.Json;
using SambarreyDart.Cloud.Leaderboard;
using SambarreyDart.Presentation.Settings;

namespace SambarreyDart.Presentation.Leaderboard;

/// <summary>Totaux d'un joueur dans l'ancien classement en ligne.</summary>
/// <param name="ColorHex">Couleur telle que publiée (<c>#RRGGBB</c>).</param>
/// <param name="X01Ppr">Moyenne par volée au 301/501 ; <c>null</c> si le joueur n'y a jamais joué.</param>
public sealed record ArchivedPlayer(
    string Name, string ColorHex, long Wins, long Games, long Seconds, long Thirds, long PodiumPoints, double? X01Ppr);

/// <summary>
/// Copie locale des totaux de l'ancien classement en ligne, prise au premier lancement.
///
/// Ces totaux ne se recalculent pas (les parties qui les ont produits ne sont pas là) : ils sont gardés à
/// part de la base, et s'effacent devant elle dès que les vraies parties ont été importées.
/// </summary>
public sealed class ArchivedLeaderboard(IKeyValueStore store)
{
    private const string SnapshotKey = "archived_leaderboard";
    private const string SupersededKey = "archived_leaderboard_superseded";
    private const string OwnerKey = "leaderboard_owner";
    private const string PublishedVersionKey = "leaderboard_published_version";
    private const string ImportedGamesKey = "archived_leaderboard_imported_games";

    private readonly object _gate = new();
    private Snapshot? _snapshot;

    /// <summary>Levé après <see cref="Store"/> et <see cref="MarkSuperseded"/>, sur le thread de l'appelant.</summary>
    public event Action? Changed;

    /// <summary>Les joueurs, dans l'ordre du classement publié. Vide si rien n'a été récupéré.</summary>
    public IReadOnlyList<ArchivedPlayer> Players => Current.Players;

    /// <summary>Date de la dernière publication de l'ancien classement.</summary>
    public DateTimeOffset? UpdatedAt => Current.UpdatedAt;

    /// <summary>Vrai s'il y a des totaux à montrer et qu'aucune vraie partie n'est venue les remplacer.</summary>
    public bool IsVisible => Players.Count > 0 && !IsSuperseded;

    /// <summary>Vrai dès que de vraies parties ont été importées sur cet appareil.</summary>
    public bool IsSuperseded => store.GetBool(SupersededKey, false);

    /// <summary>Vrai si le classement en ligne vient de cet appareil : ce n'est alors pas un ancien classement.</summary>
    public bool IsPublishedHere => store.GetBool(OwnerKey, false);

    /// <summary>Vrai si l'ancien classement en ligne reste à récupérer.</summary>
    public bool IsMissing => Players.Count == 0 && !IsSuperseded && !IsPublishedHere;

    /// <summary>Lu au premier besoin : construire le service ne coûte rien au démarrage.</summary>
    private Snapshot Current
    {
        get
        {
            lock (_gate) return _snapshot ??= Read(store.GetString(SnapshotKey));
        }
    }

    /// <summary>Remplace la copie. Un classement sans joueur est ignoré : il effacerait une copie utile.</summary>
    public void Store(RemoteLeaderboard leaderboard)
    {
        var players = new List<ArchivedPlayer>(leaderboard.Players.Count);
        foreach (var fields in leaderboard.Players)
        {
            if (Text(fields, "name") is not { } name || string.IsNullOrWhiteSpace(name)) continue;
            var ppr = Number(fields, "x01PPR");
            players.Add(new ArchivedPlayer(
                name.Trim(),
                Text(fields, "avatarColorHex") ?? "",
                (long)Number(fields, "totalWins"),
                (long)Number(fields, "gamesPlayed"),
                (long)Number(fields, "secondPlaces"),
                (long)Number(fields, "thirdPlaces"),
                (long)Number(fields, "podiumPoints"),
                ppr > 0 ? ppr : null));
        }
        if (players.Count == 0) return;

        var snapshot = new Snapshot(leaderboard.UpdatedAt, players);
        lock (_gate)
        {
            store.SetString(SnapshotKey, Write(snapshot));
            _snapshot = snapshot;
        }
        Changed?.Invoke();
        OnMatchesImported(store.GetInt(ImportedGamesKey, 0));
    }

    /// <summary>Version du classement en ligne écrite par cet appareil en dernier.</summary>
    public string? PublishedVersion => store.GetString(PublishedVersionKey);

    public void MarkPublishedHere(string? version)
    {
        store.SetString(PublishedVersionKey, version);
        if (!IsPublishedHere) store.SetBool(OwnerKey, true);
    }

    /// <summary>
    /// À appeler après un import, avec le total des parties jouées, tous joueurs additionnés. L'archive n'est
    /// remplacée que si les vraies parties sont bien revenues : restaurer une sauvegarde de cet appareil, qui ne les
    /// contient pas, ne doit ni la cacher ni ouvrir la publication en ligne. Sans archive à comparer (import fait hors
    /// ligne), le total est noté et la question tranchée quand elle arrive.
    /// </summary>
    public void OnMatchesImported(long localGamesPlayed)
    {
        if (localGamesPlayed <= 0) return;
        if (Players.Count == 0) store.SetInt(ImportedGamesKey, (int)Math.Min(localGamesPlayed, int.MaxValue));
        else if (localGamesPlayed >= Players.Sum(player => player.Games)) MarkSuperseded();
    }

    /// <summary>De vraies parties ont été importées : l'archive ferait double compte, elle n'est plus montrée.</summary>
    public void MarkSuperseded()
    {
        if (IsSuperseded) return;
        store.SetBool(SupersededKey, true);
        Changed?.Invoke();
    }

    private static string? Text(IReadOnlyDictionary<string, object?> fields, string key) =>
        fields.TryGetValue(key, out var value) ? value as string : null;

    private static double Number(IReadOnlyDictionary<string, object?> fields, string key) =>
        fields.TryGetValue(key, out var value)
            ? value switch
            {
                long number => number,
                int number => number,
                double number when double.IsFinite(number) => number,
                _ => 0,
            }
            : 0;

    private static string Write(Snapshot snapshot)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            if (snapshot.UpdatedAt is { } date) writer.WriteNumber("updatedAt", date.ToUnixTimeMilliseconds());
            writer.WriteStartArray("players");
            foreach (var player in snapshot.Players)
            {
                writer.WriteStartObject();
                writer.WriteString("name", player.Name);
                writer.WriteString("color", player.ColorHex);
                writer.WriteNumber("wins", player.Wins);
                writer.WriteNumber("games", player.Games);
                writer.WriteNumber("seconds", player.Seconds);
                writer.WriteNumber("thirds", player.Thirds);
                writer.WriteNumber("podiumPoints", player.PodiumPoints);
                if (player.X01Ppr is { } ppr) writer.WriteNumber("x01Ppr", ppr);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>Une copie absente ou abîmée vaut une copie vide : elle ne doit jamais empêcher l'app de s'ouvrir.</summary>
    private static Snapshot Read(string? json)
    {
        if (string.IsNullOrEmpty(json)) return Snapshot.Empty;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var players = new List<ArchivedPlayer>();
            foreach (var player in root.GetProperty("players").EnumerateArray())
            {
                players.Add(new ArchivedPlayer(
                    player.GetProperty("name").GetString() ?? "",
                    player.GetProperty("color").GetString() ?? "",
                    player.GetProperty("wins").GetInt64(),
                    player.GetProperty("games").GetInt64(),
                    player.GetProperty("seconds").GetInt64(),
                    player.GetProperty("thirds").GetInt64(),
                    player.GetProperty("podiumPoints").GetInt64(),
                    player.TryGetProperty("x01Ppr", out var ppr) ? ppr.GetDouble() : null));
            }
            DateTimeOffset? updatedAt = root.TryGetProperty("updatedAt", out var date)
                ? DateTimeOffset.FromUnixTimeMilliseconds(date.GetInt64())
                : null;
            return new Snapshot(updatedAt, players);
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException
                                          or FormatException or ArgumentOutOfRangeException)
        {
            return Snapshot.Empty;
        }
    }

    private sealed record Snapshot(DateTimeOffset? UpdatedAt, IReadOnlyList<ArchivedPlayer> Players)
    {
        public static readonly Snapshot Empty = new(null, []);
    }
}
