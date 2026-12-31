using Microsoft.Data.Sqlite;
using SambarreyDart.Data.Schema;

namespace SambarreyDart.Data;

/// <summary>
/// La base SQLite de l'app : une seule connexion, ouverte une fois et gardée ouverte.
///
/// Le schéma est celui de l'ancienne app Android (Room, version 9), au nom de table, de colonne et
/// d'index près : une base copiée depuis l'ancienne tablette s'ouvre telle quelle, et une base plus
/// ancienne (versions 1 à 8) est amenée en version 9 par les mêmes migrations additives.
///
/// Aucune synchronisation ici : c'est <see cref="DartRepository"/> qui sérialise les accès.
/// </summary>
public sealed class DartDatabase : IDisposable
{
    /// <summary>Nom du fichier de base, celui de l'ancienne app.</summary>
    public const string DatabaseName = "sambarrey_dart_db";

    /// <summary>Version du schéma (<c>PRAGMA user_version</c>), celle de Room dans l'ancienne app.</summary>
    public const int SchemaVersion = DartSchema.Version;

    static DartDatabase()
    {
        // Microsoft.Data.Sqlite sait charger sa bibliothèque SQLite tout seul, mais en la cherchant
        // par réflexion : sur iOS (compilé AOT, code inutilisé retiré), autant la désigner nous-mêmes.
        SQLitePCL.Batteries_V2.Init();
    }

    private DartDatabase(SqliteConnection connection)
    {
        Connection = connection;
    }

    /// <summary>La connexion unique, ouverte, clés étrangères actives.</summary>
    public SqliteConnection Connection { get; }

    /// <summary>
    /// Ouvre la base du fichier <paramref name="path"/>. Crée le schéma si le fichier est neuf ;
    /// ouvre telle quelle une base Room v9 ; migre une base Room v1 à v8 jusqu'en v9.
    /// </summary>
    public static DartDatabase Open(string path)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            // Une seule connexion pour toute l'app : le pool ne servirait qu'à garder le fichier
            // verrouillé après Dispose (gênant pour remplacer la base à l'import).
            Pooling = false,
        }.ToString();
        return OpenConnection(connectionString);
    }

    /// <summary>Base en mémoire, pour les tests et pour charger un export avant fusion.</summary>
    public static DartDatabase OpenInMemory() => OpenConnection("Data Source=:memory:");

    private static DartDatabase OpenConnection(string connectionString)
    {
        var connection = new SqliteConnection(connectionString);
        try
        {
            connection.Open();
            DartSchema.EnsureLatest(connection);
            // Room l'active à chaque ouverture ; SQLite, lui, le laisse coupé par défaut, et sans
            // lui les ON DELETE CASCADE ne font rien.
            DartSchema.Execute(connection, "PRAGMA foreign_keys = ON");
            return new DartDatabase(connection);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public void Dispose() => Connection.Dispose();
}
