using Microsoft.Data.Sqlite;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// Base SQLite du service. Chaque appel ouvre une connexion du groupe tenu par Microsoft.Data.Sqlite.
/// </summary>
public sealed class Database
{
    private readonly string _connectionString;

    public Database(string directory)
    {
        FilePath = Path.Combine(directory, "comptes.db");
        _connectionString = new SqliteConnectionStringBuilder { DataSource = FilePath, ForeignKeys = true }.ToString();
    }

    public string FilePath { get; }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    /// <summary>Crée la base si elle n'existe pas. Le mode WAL laisse lire pendant une écriture.</summary>
    public void Initialize()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode = WAL;";
        command.ExecuteNonQuery();
    }

    public bool IsReachable()
    {
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA schema_version;";
            return command.ExecuteScalar() != null;
        }
        catch (SqliteException)
        {
            return false;
        }
    }
}
