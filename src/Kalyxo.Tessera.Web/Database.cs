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
        // Une clé sans compte est une clé interne, sans quota : une clé de compte ne doit donc jamais perdre le sien
        """
        CREATE TABLE accounts (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            email TEXT NOT NULL UNIQUE,
            created_at TEXT NOT NULL,
            monthly_limit INTEGER NOT NULL
        );
        CREATE TABLE login_links (hash BLOB PRIMARY KEY, email TEXT NOT NULL, expires_at INTEGER NOT NULL, used_at INTEGER);
        CREATE TABLE sessions (
            hash BLOB PRIMARY KEY,
            account_id INTEGER NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
            expires_at INTEGER NOT NULL
        );
        CREATE INDEX sessions_account ON sessions(account_id);
        CREATE TABLE usage (
            account_id INTEGER NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
            month TEXT NOT NULL,
            calls INTEGER NOT NULL,
            PRIMARY KEY (account_id, month)
        );
        CREATE TABLE past_accounts (email_hash BLOB PRIMARY KEY, month TEXT NOT NULL, calls INTEGER NOT NULL, monthly_limit INTEGER NOT NULL);
        CREATE TABLE mail_days (day TEXT PRIMARY KEY, links INTEGER NOT NULL);
        ALTER TABLE api_keys ADD COLUMN account_id INTEGER REFERENCES accounts(id);
        ALTER TABLE api_keys ADD COLUMN form TEXT;
        CREATE INDEX api_keys_account ON api_keys(account_id);
        CREATE UNIQUE INDEX api_keys_form ON api_keys(form);
        """,
    ];

    private readonly string _connectionString;

    public Database(string directory)
    {
        DirectoryPath = directory;
        FilePath = Path.Combine(directory, "comptes.db");
        // Sans création : si le fichier disparaît, le service doit le dire et non repartir d'une base vide
        _connectionString = new SqliteConnectionStringBuilder { DataSource = FilePath, ForeignKeys = true, Mode = SqliteOpenMode.ReadWrite }.ToString();
    }

    public string DirectoryPath { get; }

    public string FilePath { get; }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        // busy_timeout : SQLite réessaie lui-même en quelques millisecondes ; sans lui, chaque croisement coûte 150 ms.
        // NORMAL : une coupure de courant peut perdre les derniers appels comptés, jamais abîmer la base.
        // secure_delete : une adresse supprimée est effacée du fichier, pas seulement oubliée.
        Execute(connection, null, "PRAGMA busy_timeout = 5000; PRAGMA synchronous = NORMAL; PRAGMA secure_delete = ON;");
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
