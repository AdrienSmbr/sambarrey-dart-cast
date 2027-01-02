using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using SambarreyDart.Data.Schema;

namespace SambarreyDart.Data.Transfer;

/// <summary>
/// Sauvegarde et restauration de la base au format SQL lisible, et fusion d'une autre base dans celle-ci.
///
/// L'export produit un fichier <c>.sql</c> contenant les INSERT de toutes les tables ; l'import rejoue
/// ce fichier. Le format est celui de l'ancienne app Android : une sauvegarde faite là-bas se restaure
/// ici, et inversement. Seuls les INSERT et DELETE sur les tables connues sont exécutés : un fichier
/// contenant autre chose (DROP, ATTACH…) est ignoré ligne à ligne plutôt que d'être appliqué aveuglément.
///
/// L'import rejoue les identifiants du fichier tels quels : il restaure, il ne mélange pas. Pour
/// ajouter le contenu d'un autre appareil à ce qui a déjà été joué ici, c'est <see cref="MergeAsync(Stream)"/>.
/// </summary>
public sealed class DatabaseTransfer
{
    /// <summary>Les seize premiers octets de tout fichier SQLite.</summary>
    private static readonly byte[] SqliteHeader = Encoding.ASCII.GetBytes("SQLite format 3\0");

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly DartRepository _repository;

    public DatabaseTransfer(DartRepository repository)
    {
        _repository = repository;
    }

    // -------------------------------------------------------------- EXPORT

    /// <summary>Écrit la sauvegarde SQL dans <paramref name="output"/>, que l'appelant garde ouvert.</summary>
    public async Task<TransferResult> ExportAsync(Stream output)
    {
        try
        {
            var rows = await _repository.ReadAsync(connection =>
            {
                var count = 0;
                using var writer = new StreamWriter(output, Utf8NoBom, bufferSize: 16 * 1024, leaveOpen: true);
                // Fin de ligne fixe : le fichier doit être le même d'où qu'il vienne.
                writer.NewLine = "\n";
                writer.WriteLine("-- Sambarrey Dart - sauvegarde SQL");
                writer.WriteLine($"-- Générée le {DateTime.Now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}");
                writer.WriteLine("-- Restauration : Paramètres > Base de données > Importer");
                writer.WriteLine();

                foreach (var table in DartTables.All)
                {
                    writer.WriteLine($"-- Table : {table}");
                    count += WriteTableInserts(connection, table, writer);
                    writer.WriteLine();
                }
                writer.Flush();
                return count;
            });
            return new TransferResult.Success($"{rows} ligne(s) exportée(s).");
        }
        catch (Exception error)
        {
            return new TransferResult.Failure($"Export impossible : {MessageOf(error)}");
        }
    }

    private static int WriteTableInserts(SqliteConnection connection, string table, TextWriter writer)
    {
        var count = 0;
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT * FROM {table}";
        using var reader = command.ExecuteReader();

        var names = new string[reader.FieldCount];
        for (var index = 0; index < names.Length; index++) names[index] = reader.GetName(index);
        var columns = string.Join(", ", names);

        var values = new string[reader.FieldCount];
        while (reader.Read())
        {
            for (var index = 0; index < values.Length; index++) values[index] = LiteralAt(reader, index);
            writer.WriteLine($"INSERT OR REPLACE INTO {table} ({columns}) VALUES ({string.Join(", ", values)});");
            count++;
        }
        return count;
    }

    /// <summary>La valeur telle qu'elle s'écrit en SQL, d'après son type réel dans la base.</summary>
    private static string LiteralAt(SqliteDataReader reader, int index) => reader.GetValue(index) switch
    {
        DBNull => "NULL",
        long integer => integer.ToString(CultureInfo.InvariantCulture),
        double real => RealLiteral(real),
        var other => "'" + Convert.ToString(other, CultureInfo.InvariantCulture)!.Replace("'", "''") + "'",
    };

    /// <summary>Un réel garde toujours sa marque de réel (« 13.0 », pas « 13 »), comme dans les
    /// fichiers de l'ancienne app.</summary>
    private static string RealLiteral(double value)
    {
        var text = value.ToString("R", CultureInfo.InvariantCulture);
        return text.AsSpan().IndexOfAny('.', 'E', 'e') >= 0 ? text : text + ".0";
    }

    // -------------------------------------------------------------- IMPORT

    /// <summary>Rejoue la sauvegarde SQL lue dans <paramref name="input"/>. Tout passe ou rien ne passe.</summary>
    /// <param name="input">Le fichier <c>.sql</c>, que l'appelant garde ouvert.</param>
    /// <param name="replaceExisting">Vide les tables avant d'insérer, pour restaurer un état exact
    /// plutôt que d'écraser ligne à ligne les données présentes.</param>
    /// <param name="progress">Avancement de 0 à 1, signalé depuis un thread de travail.</param>
    public async Task<TransferResult> ImportAsync(Stream input, bool replaceExisting, IProgress<double>? progress = null)
    {
        try
        {
            // Le tri se fait lui aussi hors du thread appelant : sur un gros fichier il figerait l'écran.
            var (accepted, skipped) = await Task.Run(() =>
            {
                using var reader = new StreamReader(input, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
                var statements = SqlScript.ReadStatements(reader);
                var allowed = statements.Where(SqlScript.IsAllowedStatement).ToList();
                return (allowed, statements.Count - allowed.Count);
            });
            // Un fichier étranger ne doit pas vider la base pour ne rien y remettre.
            if (replaceExisting && accepted.Count == 0)
            {
                throw new InvalidDataException("ce fichier ne contient aucune donnée Sambarrey Dart.");
            }

            await _repository.WriteAsync(DartTables.All, connection =>
            {
                if (replaceExisting)
                {
                    // Ordre inverse des dépendances pour respecter les clés étrangères.
                    foreach (var table in DartTables.All.Reverse()) DartSchema.Execute(connection, $"DELETE FROM {table}");
                }
                SqlScript.ExecuteAll(connection, accepted, progress);
                // Sans joueur, « remplacer » reviendrait à tout effacer : l'exception annule l'ensemble.
                if (replaceExisting && connection.ScalarLong("SELECT COUNT(*) FROM players") == 0)
                {
                    throw new InvalidDataException("ce fichier ne contient aucun joueur.");
                }
            });

            var detail = skipped > 0 ? $" ({skipped} instruction(s) ignorée(s))" : "";
            return new TransferResult.Success($"{accepted.Count} instruction(s) appliquée(s){detail}.");
        }
        catch (Exception error)
        {
            return new TransferResult.Failure($"Import impossible : {MessageOf(error)}");
        }
    }

    // -------------------------------------------------------------- FUSION

    /// <summary>
    /// Ajoute à cette base le contenu d'une autre, sans rien écraser ni dupliquer.
    ///
    /// <paramref name="input"/> est soit une sauvegarde <c>.sql</c> (d'ici ou de l'ancienne app), soit le
    /// fichier SQLite brut de l'ancienne app (<c>sambarrey_dart_db</c>), quelle que soit sa version :
    /// le format est reconnu à l'en-tête. Les joueurs sont rapprochés par leur nom, les parties déjà
    /// présentes ne sont pas réimportées, et tout le reste suit sous de nouveaux identifiants.
    /// Tout passe ou rien ne passe ; rejouer la même fusion n'ajoute rien.
    /// </summary>
    /// <param name="input">Le fichier à fusionner, que l'appelant garde ouvert.</param>
    /// <param name="progress">Avancement de 0 à 1, signalé depuis un thread de travail.</param>
    public Task<MergeResult> MergeAsync(Stream input, IProgress<double>? progress = null) =>
        MergeAsync(
            copy =>
            {
                using var file = File.Create(copy);
                input.CopyTo(file);
            },
            progress);

    /// <summary>
    /// Comme <see cref="MergeAsync(Stream)"/>, depuis un fichier. Le fichier n'est jamais modifié : on
    /// travaille sur une copie. Pour une base SQLite, ses fichiers compagnons <c>-wal</c> et
    /// <c>-shm</c> sont pris avec elle s'ils sont à côté (les dernières parties peuvent n'être que là).
    /// </summary>
    public Task<MergeResult> MergeAsync(string path, IProgress<double>? progress = null) =>
        MergeAsync(
            copy =>
            {
                File.Copy(path, copy);
                foreach (var suffix in new[] { "-wal", "-shm" })
                {
                    if (File.Exists(path + suffix)) File.Copy(path + suffix, copy + suffix);
                }
            },
            progress);

    /// <summary>Fusionne la copie que <paramref name="copyTo"/> dépose au chemin donné, dans un dossier jetable.</summary>
    private async Task<MergeResult> MergeAsync(Action<string> copyTo, IProgress<double>? progress)
    {
        var workFolder = Path.Combine(Path.GetTempPath(), "sambarrey_dart_fusion_" + Guid.NewGuid().ToString("N"));
        try
        {
            var copy = Path.Combine(workFolder, "source");
            await Task.Run(() =>
            {
                Directory.CreateDirectory(workFolder);
                copyTo(copy);
            });
            return await MergeCopyAsync(copy, progress);
        }
        catch (Exception error)
        {
            return MergeResult.Failure(MessageOf(error));
        }
        finally
        {
            TryDeleteFolder(workFolder);
        }
    }

    /// <summary>Fusionne la copie de travail <paramref name="copy"/>, qu'on a le droit de modifier.</summary>
    private async Task<MergeResult> MergeCopyAsync(string copy, IProgress<double>? progress)
    {
        // Deux moitiés à peu près égales pour un .sql : le charger, puis recopier ses lancers.
        var loading = progress is null ? null : new ProgressPart(progress, 0.0, 0.5);
        var merging = progress is null ? null : new ProgressPart(progress, 0.5, 0.5);
        using var source = await Task.Run(() => IsSqliteFile(copy) ? OpenSourceDatabase(copy) : LoadSourceScript(copy, loading));
        return await _repository.WriteAsync(DartTables.All, target => DatabaseMerger.Merge(source, target, merging));
    }

    /// <summary>Ramène l'avancement d'une étape à sa part de l'ensemble.</summary>
    private sealed class ProgressPart(IProgress<double> whole, double start, double share) : IProgress<double>
    {
        public void Report(double value) => whole.Report(start + value * share);
    }

    /// <summary>Vrai pour un fichier SQLite brut, qui se fusionne mais ne se rejoue pas comme un <c>.sql</c>.</summary>
    public static bool IsSqliteFile(string path)
    {
        using var file = File.OpenRead(path);
        var header = new byte[SqliteHeader.Length];
        return file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) == header.Length
               && header.AsSpan().SequenceEqual(SqliteHeader);
    }

    /// <summary>
    /// Ouvre le fichier SQLite de l'ancienne app et l'amène au schéma version 9 s'il est plus ancien
    /// (mêmes migrations que là-bas). Clés étrangères coupées : on ne fait que lire, et une ligne
    /// orpheline ne doit pas faire échouer toute la fusion.
    /// </summary>
    private static SqliteConnection OpenSourceDatabase(string path)
    {
        var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        try
        {
            connection.Open();
            DartSchema.Execute(connection, "PRAGMA foreign_keys = OFF");
            if (!DartSchema.HasTable(connection, DartTables.Players) || !DartSchema.HasTable(connection, DartTables.Matches))
            {
                throw new InvalidDataException("ce fichier n'est pas une base Sambarrey Dart.");
            }
            DartSchema.EnsureLatest(connection);
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Charge une sauvegarde <c>.sql</c> dans une base temporaire en mémoire, avec le même tri des
    /// instructions que l'import. La base est montée comme l'aurait été un appareil mis à jour depuis
    /// la première version : elle accepte donc aussi l'export d'une version plus ancienne.
    /// </summary>
    private static SqliteConnection LoadSourceScript(string path, IProgress<double>? progress)
    {
        List<string> statements;
        using (var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
        {
            statements = SqlScript.ReadStatements(reader);
        }
        var accepted = statements.Where(SqlScript.IsAllowedStatement).ToList();
        if (accepted.Count == 0)
        {
            throw new InvalidDataException("ce fichier ne contient aucune donnée Sambarrey Dart.");
        }

        var connection = new SqliteConnection("Data Source=:memory:");
        try
        {
            connection.Open();
            DartSchema.Execute(connection, "PRAGMA foreign_keys = OFF");
            using (var transaction = connection.BeginTransaction())
            {
                DartSchema.CreateLegacy(connection);
                SqlScript.ExecuteAll(connection, accepted, progress);
                // Un export d'avant la date d'olympiade ne la cite pas : comme la migration, on
                // reprend la date de création plutôt que de dater l'événement de 1970.
                DartSchema.Execute(connection, "UPDATE olympiads SET eventDate = createdAt WHERE eventDate = 0");
                transaction.Commit();
            }
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    // -------------------------------------------------------------- OUTILS

    /// <summary>Nom proposé pour le fichier d'export, ex. <c>sambarrey_dart_20260815_2130.sql</c>.</summary>
    public static string SuggestedFileName()
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture);
        return $"sambarrey_dart_{stamp}.sql";
    }

    private static string MessageOf(Exception error) => error switch
    {
        SqliteException { SqliteErrorCode: SQLitePCL.raw.SQLITE_FULL } => "il n'y a plus assez de place sur l'appareil.",
        // Instruction coupée, ligne qui en cite une autre absente, fichier brut abîmé.
        SqliteException
        {
            SqliteErrorCode: SQLitePCL.raw.SQLITE_ERROR or SQLitePCL.raw.SQLITE_CONSTRAINT or SQLitePCL.raw.SQLITE_CORRUPT
                or SQLitePCL.raw.SQLITE_NOTADB or SQLitePCL.raw.SQLITE_MISMATCH
        } => "ce fichier est incomplet ou abîmé.",
        _ => string.IsNullOrEmpty(error.Message) ? "erreur inconnue" : error.Message,
    };

    private static void TryDeleteFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
            // Un fichier temporaire qui reste n'est pas une raison de faire échouer la fusion.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
