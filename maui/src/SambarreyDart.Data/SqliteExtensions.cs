using Microsoft.Data.Sqlite;

namespace SambarreyDart.Data;

/// <summary>Un paramètre nommé d'une requête : son nom (avec les deux-points) et sa valeur.</summary>
internal readonly record struct SqlParameter(string Name, object? Value);

/// <summary>
/// Le peu de plomberie qu'il faut autour de <see cref="SqliteCommand"/> : SQL explicite, paramètres
/// nommés, mappeurs écrits à la main. Ni ORM ni réflexion (iOS est compilé AOT).
///
/// Une commande créée par <see cref="SqliteConnection.CreateCommand"/> rejoint d'elle-même la
/// transaction en cours sur la connexion : les DAOs n'ont donc pas à la connaître.
/// </summary>
internal static class SqliteExtensions
{
    /// <summary>Un paramètre nommé, ex. <c>P(":id", id)</c>.</summary>
    public static SqlParameter P(string name, object? value) => new(name, value);

    public static SqliteCommand Command(this SqliteConnection connection, string sql, SqlParameter[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var parameter in parameters)
        {
            command.Parameters.AddWithValue(parameter.Name, parameter.Value ?? DBNull.Value);
        }
        return command;
    }

    /// <summary>Exécute une écriture et rend le nombre de lignes touchées.</summary>
    public static int Execute(this SqliteConnection connection, string sql, params SqlParameter[] parameters)
    {
        using var command = connection.Command(sql, parameters);
        return command.ExecuteNonQuery();
    }

    /// <summary>Exécute une insertion et rend le <c>rowid</c> de la ligne insérée.</summary>
    public static long Insert(this SqliteConnection connection, string sql, params SqlParameter[] parameters)
    {
        using (var command = connection.Command(sql, parameters))
        {
            command.ExecuteNonQuery();
        }
        using var rowId = connection.CreateCommand();
        rowId.CommandText = "SELECT last_insert_rowid()";
        return (long)rowId.ExecuteScalar()!;
    }

    /// <summary>
    /// Lit toutes les lignes. <paramref name="mapper"/> reçoit le lecteur une fois, avant la première
    /// ligne, pour y repérer ses colonnes par leur nom (comme Room), et rend la fonction qui lit une ligne.
    /// </summary>
    public static List<T> Query<T>(
        this SqliteConnection connection,
        string sql,
        Func<SqliteDataReader, Func<SqliteDataReader, T>> mapper,
        params SqlParameter[] parameters)
    {
        using var command = connection.Command(sql, parameters);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        if (!reader.Read()) return rows;
        var map = mapper(reader);
        do
        {
            rows.Add(map(reader));
        }
        while (reader.Read());
        return rows;
    }

    /// <summary>Lit la première ligne, ou rend null s'il n'y en a pas.</summary>
    public static T? QueryFirstOrDefault<T>(
        this SqliteConnection connection,
        string sql,
        Func<SqliteDataReader, Func<SqliteDataReader, T>> mapper,
        params SqlParameter[] parameters)
        where T : class
    {
        using var command = connection.Command(sql, parameters);
        using var reader = command.ExecuteReader();
        return reader.Read() ? mapper(reader)(reader) : null;
    }

    /// <summary>Première colonne de la première ligne, ou null si elle est NULL ou s'il n'y a pas de ligne.</summary>
    public static object? Scalar(this SqliteConnection connection, string sql, params SqlParameter[] parameters)
    {
        using var command = connection.Command(sql, parameters);
        var value = command.ExecuteScalar();
        return value is DBNull ? null : value;
    }

    public static long ScalarLong(this SqliteConnection connection, string sql, params SqlParameter[] parameters) =>
        Convert.ToInt64(connection.Scalar(sql, parameters) ?? 0L);

    public static bool GetBool(this SqliteDataReader reader, int ordinal) => reader.GetInt64(ordinal) != 0;

    public static long? GetNullableLong(this SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);

    public static string? GetNullableString(this SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    /// <summary>
    /// Développe une liste en autant de paramètres nommés (<c>:nom0, :nom1…</c>) pour un <c>IN (…)</c>,
    /// comme Room le fait pour un paramètre de type liste. Rend le texte à placer entre parenthèses.
    /// </summary>
    public static string ExpandList<T>(string name, IReadOnlyList<T> values, List<SqlParameter> parameters)
    {
        var placeholders = new string[values.Count];
        for (var i = 0; i < values.Count; i++)
        {
            placeholders[i] = $"{name}{i}";
            parameters.Add(new SqlParameter(placeholders[i], values[i]));
        }
        return string.Join(",", placeholders);
    }
}
