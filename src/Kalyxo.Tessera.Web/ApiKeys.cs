using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Kalyxo.Tessera.Web;

/// <summary>Clé telle qu'elle est connue de la base : jamais la clé elle-même.</summary>
public sealed record ApiKey(long Id, string Name, string Prefix, string CreatedAt, string? RevokedAt);

/// <summary>
/// Clés d'accès. La base ne garde que leur empreinte SHA-256 : une clé porte 256 bits de hasard, un hachage lent
/// n'apporterait rien.
/// </summary>
public sealed class ApiKeys(Database database)
{
    private const string Header = "tsk_";
    private const int RandomBytes = 32;
    private const int KeyLength = 47;              // « tsk_ » et 43 caractères base64url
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

    /// <summary>Cherche une clé active. La base est lue à chaque appel : une révocation est immédiate.</summary>
    public ApiKey? FindActive(string key)
    {
        if (key.Length != KeyLength || !key.StartsWith(Header, StringComparison.Ordinal))
            return null;

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, prefix, created_at, revoked_at FROM api_keys WHERE hash = $hash AND revoked_at IS NULL;";
        command.Parameters.AddWithValue("$hash", Hash(key));
        using var reader = command.ExecuteReader();
        return reader.Read() ? Read(reader) : null;
    }

    public IReadOnlyList<ApiKey> List()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, prefix, created_at, revoked_at FROM api_keys ORDER BY id;";
        using var reader = command.ExecuteReader();
        var keys = new List<ApiKey>();
        while (reader.Read())
        {
            keys.Add(Read(reader));
        }

        return keys;
    }

    /// <returns>Faux si aucune clé active ne porte cet identifiant.</returns>
    public bool Revoke(long id)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE api_keys SET revoked_at = $now WHERE id = $id AND revoked_at IS NULL;";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$now", Now());
        return command.ExecuteNonQuery() == 1;
    }

    private static byte[] Hash(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(key));

    private static string Now() => DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static ApiKey Read(SqliteDataReader reader)
    {
        return new ApiKey(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4));
    }
}
