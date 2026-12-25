using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Kalyxo.Tessera.Web;

/// <summary>Suite d'une demande de création par un client.</summary>
public enum KeyCreation { Created, AlreadyCreated, TooManyActive, TooManyToday }

/// <summary>Clé telle qu'elle est connue de la base : jamais la clé elle-même.</summary>
public sealed record ApiKey(long Id, string Name, string Prefix, string CreatedAt, string? RevokedAt, long? AccountId);

/// <summary>
/// Clés d'accès. La base ne garde que leur empreinte SHA-256 : une clé porte 256 bits de hasard, un hachage lent
/// n'apporterait rien.
/// </summary>
public sealed class ApiKeys(Database database)
{
    private const string Header = "tsk_";
    private const int RandomBytes = 32;
    private const int KeyLength = 47;              // « tsk_ » et 43 caractères base64url
    private const string Columns = "id, name, prefix, created_at, revoked_at, account_id";

    public const int MaxActive = 5;
    public const int MaxPerDay = 20;

    private const int PrefixLength = 12;           // « tsk_ » et 8 caractères, pour reconnaître une clé dans une liste

    /// <summary>Crée une clé. Elle n'est rendue qu'ici : elle ne pourra plus être relue.</summary>
    public string Create(string name)
    {
        var key = Header + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(RandomBytes));

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO api_keys (name, prefix, hash, created_at) VALUES ($name, $prefix, $hash, $now);";
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$prefix", key.Substring(0, PrefixLength));
        command.Parameters.AddWithValue("$hash", Hash(key));
        command.Parameters.AddWithValue("$now", Now());
        command.ExecuteNonQuery();
        return key;
    }

    /// <summary>
    /// Crée la clé d'un compte. Les limites sont dans l'écriture elle-même : deux demandes simultanées ne les dépassent pas.
    /// </summary>
    /// <param name="accountId">Compte.</param>
    /// <param name="name">Nom choisi.</param>
    /// <param name="form">Numéro du formulaire : le renvoyer ne crée pas une seconde clé.</param>
    /// <param name="now">Instant présent.</param>
    public (KeyCreation Result, string? Key) CreateFor(long accountId, string name, string form, DateTimeOffset now)
    {
        var key = Header + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(RandomBytes));
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO api_keys (name, prefix, hash, created_at, account_id, form)
            SELECT $name, $prefix, $hash, $now, id, $form FROM accounts
            WHERE id = $account
              AND (SELECT COUNT(*) FROM api_keys WHERE account_id = $account AND revoked_at IS NULL) < $active
              AND (SELECT COUNT(*) FROM api_keys WHERE account_id = $account AND created_at >= $today) < $daily
            ON CONFLICT (form) DO NOTHING;
            """;
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$prefix", key.Substring(0, PrefixLength));
        command.Parameters.AddWithValue("$hash", Hash(key));
        command.Parameters.AddWithValue("$now", Text(now));
        command.Parameters.AddWithValue("$today", Text(now).Substring(0, 10));
        command.Parameters.AddWithValue("$account", accountId);
        command.Parameters.AddWithValue("$form", form);
        command.Parameters.AddWithValue("$active", MaxActive);
        command.Parameters.AddWithValue("$daily", MaxPerDay);
        if (command.ExecuteNonQuery() == 1)
            return (KeyCreation.Created, key);

        command.CommandText = """
            SELECT CASE WHEN EXISTS (SELECT 1 FROM api_keys WHERE form = $form) THEN 1
                        WHEN (SELECT COUNT(*) FROM api_keys WHERE account_id = $account AND revoked_at IS NULL) >= $active THEN 2
                        ELSE 3 END;
            """;
        return ((KeyCreation)Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture), null);
    }

    /// <summary>Cherche une clé active. La base est lue à chaque appel : une révocation est immédiate.</summary>
    public ApiKey? FindActive(string key)
    {
        if (key.Length != KeyLength || !key.StartsWith(Header, StringComparison.Ordinal))
            return null;

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + " FROM api_keys WHERE hash = $hash AND revoked_at IS NULL;";
        command.Parameters.AddWithValue("$hash", Hash(key));
        using var reader = command.ExecuteReader();
        return reader.Read() ? Read(reader) : null;
    }

    /// <param name="accountId">Un seul compte, ou toutes les clés.</param>
    public IReadOnlyList<ApiKey> List(long? accountId = null)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + " FROM api_keys WHERE $account IS NULL OR account_id = $account ORDER BY id;";
        command.Parameters.AddWithValue("$account", (object?)accountId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var keys = new List<ApiKey>();
        while (reader.Read())
        {
            keys.Add(Read(reader));
        }

        return keys;
    }

    /// <param name="id">Numéro de la clé.</param>
    /// <param name="accountId">Compte qui doit la posséder ; absent pour l'exploitant.</param>
    /// <returns>Faux si aucune clé active ne porte cet identifiant, ou si elle est à un autre.</returns>
    public bool Revoke(long id, long? accountId = null)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE api_keys SET revoked_at = $now WHERE id = $id AND revoked_at IS NULL AND ($account IS NULL OR account_id = $account);";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$account", (object?)accountId ?? DBNull.Value);
        command.Parameters.AddWithValue("$now", Now());
        return command.ExecuteNonQuery() == 1;
    }

    private static byte[] Hash(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(key));

    private static string Now() => Text(DateTimeOffset.UtcNow);

    /// <summary>Date telle qu'elle est écrite dans la base.</summary>
    public static string Text(DateTimeOffset date) => date.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static ApiKey Read(SqliteDataReader reader)
    {
        return new ApiKey(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetInt64(5));
    }
}
