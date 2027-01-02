using Microsoft.Data.Sqlite;

namespace SambarreyDart.Data.Tests.Support;

/// <summary>
/// Le schéma d'une base tel que SQLite le voit.
///
/// Colonnes (nom, type, obligatoire, place dans la clé primaire), index et clés étrangères : exactement
/// ce que Room comparait au démarrage. La comparaison passe par les <c>PRAGMA</c> et non par le texte
/// des <c>CREATE TABLE</c> : après un <c>ALTER TABLE</c>, SQLite réécrit ce texte à sa façon alors que
/// le schéma, lui, est bien le bon. La valeur par défaut d'une colonne est volontairement ignorée :
/// Room ne la vérifiait pas, et un <c>ALTER TABLE</c> en pose toujours une.
/// </summary>
internal static class SchemaSnapshot
{
    /// <summary>Toutes les tables de données de la base (hors tables internes de SQLite, de Room et d'Android).</summary>
    public static SortedDictionary<string, string> Of(SqliteConnection connection, string namePattern = "%")
    {
        var tables = new List<string>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText =
                "SELECT name FROM sqlite_master WHERE type = 'table' AND name LIKE $pattern "
                + "AND name NOT LIKE 'sqlite_%' AND name NOT IN ('room_master_table', 'android_metadata')";
            command.Parameters.AddWithValue("$pattern", namePattern);
            using var reader = command.ExecuteReader();
            while (reader.Read()) tables.Add(reader.GetString(0));
        }

        var schema = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var table in tables) schema[table] = Table(connection, table);
        return schema;
    }

    /// <summary>Le schéma d'une table, en une ligne comparable.</summary>
    public static string Table(SqliteConnection connection, string table)
    {
        var columns = Rows(
            connection,
            $"PRAGMA table_info(`{table}`)",
            reader => $"{reader.GetString(1)} {reader.GetString(2)} {reader.GetInt32(3)} {reader.GetInt32(5)}");

        var foreignKeys = Rows(
            connection,
            $"PRAGMA foreign_key_list(`{table}`)",
            reader => $"{reader.GetString(2)} {reader.GetString(3)} {reader.GetString(4)} {reader.GetString(5)} {reader.GetString(6)}");

        // Les index créés d'office par SQLite pour les clés primaires composées ne font pas partie du
        // schéma déclaré. La colonne indexée, elle, en fait partie.
        var indices = new List<string>();
        foreach (var (name, unique) in Rows(
                     connection, $"PRAGMA index_list(`{table}`)", reader => (reader.GetString(1), reader.GetInt32(2))))
        {
            if (name.StartsWith("sqlite_autoindex_", StringComparison.Ordinal)) continue;
            // Ajouté par cette app par-dessus le schéma de Room, vérifié par DatabaseTuningTest.
            if (name == DartDatabase.StatsIndexName) continue;
            var indexed = Rows(connection, $"PRAGMA index_info(`{name}`)", reader => reader.GetString(2));
            indices.Add($"{name}({string.Join(",", indexed)}) unique={unique}");
        }

        columns.Sort(StringComparer.Ordinal);
        foreignKeys.Sort(StringComparer.Ordinal);
        indices.Sort(StringComparer.Ordinal);
        return $"colonnes=[{string.Join(", ", columns)}] clésÉtrangères=[{string.Join(", ", foreignKeys)}] index=[{string.Join(", ", indices)}]";
    }

    private static List<T> Rows<T>(SqliteConnection connection, string sql, Func<SqliteDataReader, T> map)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read()) rows.Add(map(reader));
        return rows;
    }
}
