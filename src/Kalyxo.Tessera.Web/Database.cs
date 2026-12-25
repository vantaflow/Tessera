using Microsoft.Data.Sqlite;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// Base SQLite du service. Chaque appel ouvre une connexion du groupe tenu par Microsoft.Data.Sqlite.
/// </summary>
public sealed class Database
{
    // Chaque version ajoute sans rien retirer : un programme plus ancien sait lire une base plus récente,
    // ce qui permet de revenir en arrière après un déploiement.
    private static readonly string[] Migrations =
    [
        """
        CREATE TABLE api_keys (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            name TEXT NOT NULL,
            prefix TEXT NOT NULL,
            hash BLOB NOT NULL UNIQUE,
            created_at TEXT NOT NULL,
            revoked_at TEXT
        );
        """,
    ];

    private readonly string _connectionString;

    public Database(string directory)
    {
        FilePath = Path.Combine(directory, "comptes.db");
        // Sans création : si le fichier disparaît, le service doit le dire et non repartir d'une base vide
        _connectionString = new SqliteConnectionStringBuilder { DataSource = FilePath, ForeignKeys = true, Mode = SqliteOpenMode.ReadWrite }.ToString();
    }

    public string FilePath { get; }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    /// <summary>
    /// Crée la base si elle n'existe pas, lisible par son seul propriétaire, et la met à jour. Le mode WAL laisse lire
    /// pendant une écriture.
    /// </summary>
    public void Initialize()
    {
        if (!File.Exists(FilePath))
        {
            var options = new FileStreamOptions { Mode = FileMode.OpenOrCreate, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

            using var file = new FileStream(FilePath, options);
        }

        // Une base restaurée peut arriver avec des droits plus larges
        if (!OperatingSystem.IsWindows())
        {
            foreach (var path in new[] { FilePath, FilePath + "-wal", FilePath + "-shm" }.Where(File.Exists))
            {
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }

        using var connection = Open();
        Execute(connection, null, "PRAGMA journal_mode = WAL;");

        // Transaction immédiate : le service et la ligne de commande peuvent démarrer en même temps
        using var transaction = connection.BeginTransaction(deferred: false);
        using var read = connection.CreateCommand();
        read.Transaction = transaction;
        read.CommandText = "PRAGMA user_version;";
        var version = Convert.ToInt32(read.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        for (var i = version; i < Migrations.Length; i++)
        {
            Execute(connection, transaction, Migrations[i] + $"PRAGMA user_version = {i + 1};");
        }

        transaction.Commit();
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public bool IsReachable()
    {
        // Une connexion gardée ouverte lit encore un fichier supprimé : sa présence se vérifie à part
        if (!File.Exists(FilePath))
            return false;

        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM api_keys LIMIT 1;";
            return command.ExecuteScalar() != null;
        }
        catch (SqliteException)
        {
            return false;
        }
    }
}
