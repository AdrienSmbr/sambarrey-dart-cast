using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace SambarreyDart.Data.Transfer;

/// <summary>
/// Lecture d'un fichier de sauvegarde <c>.sql</c> : découpage en instructions, tri de celles qu'on
/// accepte de rejouer, exécution.
/// </summary>
internal static partial class SqlScript
{
    [GeneratedRegex(@"[\s(]+")]
    private static partial Regex WordSeparator();

    /// <summary>Découpe le fichier en instructions, en ignorant commentaires et lignes vides.</summary>
    public static List<string> ReadStatements(TextReader reader)
    {
        var statements = new List<string>();
        var current = new System.Text.StringBuilder();

        while (reader.ReadLine() is { } rawLine)
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("--", StringComparison.Ordinal)) continue;

            current.Append(line);
            if (line.EndsWith(';'))
            {
                var statement = current.ToString();
                statements.Add(statement[..^1].Trim());
                current.Clear();
            }
            else
            {
                current.Append(' ');
            }
        }

        if (!string.IsNullOrWhiteSpace(current.ToString())) statements.Add(current.ToString().Trim());
        return statements;
    }

    /// <summary>
    /// Vrai pour les seules instructions qu'on accepte de rejouer : INSERT et DELETE sur une table connue.
    ///
    /// La table visée est lue exactement, pas cherchée dans la ligne : <c>players</c> est un morceau de
    /// <c>match_players</c> comme de <c>olympiad_match_players</c>, si bien qu'un simple « contient »
    /// laisserait passer n'importe quelle table dont le nom contient celui d'une table connue.
    /// </summary>
    public static bool IsAllowedStatement(string statement)
    {
        var table = TargetTable(statement);
        if (table is null) return false;
        foreach (var known in DartTables.All)
        {
            if (string.Equals(known, table, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>Nom de la table d'un INSERT ou d'un DELETE, ou null pour tout le reste.</summary>
    internal static string? TargetTable(string statement)
    {
        var words = WordSeparator().Split(statement).Where(word => !string.IsNullOrWhiteSpace(word)).ToList();
        if (words.Count == 0) return null;

        int start;
        switch (words[0].ToUpperInvariant())
        {
            case "INSERT":
                start = words.FindIndex(word => string.Equals(word, "INTO", StringComparison.OrdinalIgnoreCase)) + 1;
                break;
            case "DELETE":
                start = words.FindIndex(word => string.Equals(word, "FROM", StringComparison.OrdinalIgnoreCase)) + 1;
                break;
            default:
                return null;
        }
        return start < words.Count ? words[start].Trim('`', '"', '[', ']', ';') : null;
    }

    /// <summary>
    /// Exécute la première instruction de <paramref name="sql"/>, et elle seule.
    ///
    /// Une « instruction » du fichier est une ligne terminée par un point-virgule : rien n'empêche
    /// qu'elle en cache une seconde derrière un autre point-virgule (<c>INSERT … ; DROP TABLE …</c>).
    /// Android n'en compilait que la première ; une commande ordinaire, ici, les exécuterait toutes,
    /// et le tri des instructions autorisées ne servirait plus à rien. On passe donc par la
    /// préparation directe, qui s'arrête à la première.
    /// </summary>
    public static void ExecuteFirstStatement(SqliteConnection connection, string sql)
    {
        var handle = connection.Handle ?? throw new InvalidOperationException("La connexion n'est pas ouverte.");
        var rc = raw.sqlite3_prepare_v2(handle, sql, out var statement, out _);
        SqliteException.ThrowExceptionForRC(rc, handle);
        using (statement)
        {
            do
            {
                rc = raw.sqlite3_step(statement);
            }
            while (rc == raw.SQLITE_ROW);
            SqliteException.ThrowExceptionForRC(rc, handle);
        }
    }
}
