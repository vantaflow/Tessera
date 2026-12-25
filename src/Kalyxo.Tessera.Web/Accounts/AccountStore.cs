using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Kalyxo.Tessera.Web.Accounts;

public sealed record Account(long Id, string Email, string CreatedAt, long MonthlyLimit);

/// <summary>Résultat d'un appel compté : ce qui a été pris, sur quelle limite. Refusé si Calls est null.</summary>
public readonly record struct QuotaTake(bool AccountExists, long? Calls, long Limit);

/// <summary>
/// Comptes, liens de connexion, sessions et usage. Jetons et sessions n'y sont que par leur empreinte.
/// </summary>
public sealed class AccountStore(Database database, TimeProvider clock)
{
    public const int DefaultMonthlyLimit = 1000;

    public static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(30);

    private const int SecretBytes = 32;
    private const int TokenLength = 43;            // 32 octets en base64url

    private string DeletedPath => Path.Combine(database.DirectoryPath, "comptes-supprimes.txt");

    public Account? Find(string email) => FindBy("email = $value", email);

    public Account? Find(long id) => FindBy("id = $value", id);

    public IReadOnlyList<(Account Account, long Calls)> List()
    {
        using var connection = database.Open();
        using var command = Command(connection, null, """
            SELECT a.id, a.email, a.created_at, a.monthly_limit, COALESCE(u.calls, 0) FROM accounts a
            LEFT JOIN usage u ON u.account_id = a.id AND u.month = $month ORDER BY a.id;
            """, ("$month", Month(clock.GetUtcNow())));
        using var reader = command.ExecuteReader();
        var accounts = new List<(Account, long)>();
        while (reader.Read())
            accounts.Add((Read(reader), reader.GetInt64(4)));

        return accounts;
    }

    /// <returns>Null si l'adresse a déjà un compte.</returns>
    public Account? Create(string email, long monthlyLimit = DefaultMonthlyLimit)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var isNew = Insert(connection, transaction, email, monthlyLimit);
        transaction.Commit();
        return isNew ? Find(email) : null;
    }

    public bool SetLimit(long id, long monthlyLimit)
    {
        using var connection = database.Open();
        using var command = Command(connection, null, "UPDATE accounts SET monthly_limit = $limit WHERE id = $id;", ("$limit", monthlyLimit), ("$id", id));
        return command.ExecuteNonQuery() == 1;
    }

    /// <summary>Crée un lien de connexion. Le jeton n'est rendu qu'ici.</summary>
    /// <param name="email">Adresse, déjà normalisée.</param>
    /// <param name="canCreate">Faux : seulement si l'adresse a un compte.</param>
    /// <returns>Null si l'adresse n'a pas droit à un lien.</returns>
    public string? CreateLink(string email, bool canCreate = false)
    {
        var token = NewToken();
        using var connection = database.Open();
        using var command = Command(connection, null, "INSERT INTO login_links (hash, email, expires_at) SELECT $hash, $email, $expires WHERE $open OR EXISTS (SELECT 1 FROM accounts WHERE email = $email);",
            ("$hash", Hash(token)), ("$email", email), ("$expires", Seconds(clock.GetUtcNow() + LinkLifetime)), ("$open", canCreate));
        return command.ExecuteNonQuery() == 1 ? token : null;
    }

    /// <summary>Adresse d'un lien encore bon, sans le consommer : un antivirus ouvre les liens avant leur destinataire.</summary>
    public string? PeekLink(string? token)
    {
        if (!IsToken(token))
            return null;

        using var connection = database.Open();
        using var command = Command(connection, null, "SELECT email FROM login_links WHERE hash = $hash AND used_at IS NULL AND expires_at > $now;",
            ("$hash", Hash(token!)), ("$now", Seconds(clock.GetUtcNow())));
        return command.ExecuteScalar() as string;
    }

    /// <summary>
    /// Consomme un lien et ouvre une session, d'un seul tenant : deux clics simultanés n'en ouvrent qu'une.
    /// </summary>
    /// <param name="token">Jeton du lien.</param>
    /// <param name="canCreate">Vrai si les inscriptions sont ouvertes à cet instant.</param>
    /// <returns>Le jeton de session, ou null.</returns>
    public string? UseLink(string? token, bool canCreate)
    {
        // Lu d'abord : un jeton inventé ne doit pas prendre le verrou d'écriture, que chaque appel de l'API attend aussi
        if (PeekLink(token) == null)
            return null;

        var now = clock.GetUtcNow();
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var use = Command(connection, transaction,
            "UPDATE login_links SET used_at = $now WHERE hash = $hash AND used_at IS NULL AND expires_at > $now RETURNING email;",
            ("$hash", Hash(token!)), ("$now", Seconds(now)));
        if (use.ExecuteScalar() is not string email)
            return null;

        if (canCreate)
            Insert(connection, transaction, email, DefaultMonthlyLimit);

        var session = NewToken();
        using var open = Command(connection, transaction,
            "INSERT INTO sessions (hash, account_id, expires_at) SELECT $hash, id, $expires FROM accounts WHERE email = $email;",
            ("$hash", Hash(session)), ("$email", email), ("$expires", Seconds(now + SessionLifetime)));
        var isOpen = open.ExecuteNonQuery() == 1;
        transaction.Commit();
        return isOpen ? session : null;
    }

    public Account? FindBySession(string? session)
    {
        if (!IsToken(session))
            return null;

        using var connection = database.Open();
        using var command = Command(connection, null, """
            SELECT a.id, a.email, a.created_at, a.monthly_limit FROM sessions s JOIN accounts a ON a.id = s.account_id
            WHERE s.hash = $hash AND s.expires_at > $now;
            """, ("$hash", Hash(session!)), ("$now", Seconds(clock.GetUtcNow())));
        using var reader = command.ExecuteReader();
        return reader.Read() ? Read(reader) : null;
    }

    public void EndSession(string session)
    {
        using var connection = database.Open();
        using var command = Command(connection, null, "DELETE FROM sessions WHERE hash = $hash;", ("$hash", Hash(session)));
        command.ExecuteNonQuery();
    }

    /// <param name="accountId">Un compte, ou tous : après une restauration, les sessions fermées depuis la copie revivraient.</param>
    public void EndSessions(long? accountId)
    {
        using var connection = database.Open();
        using var command = Command(connection, null, "DELETE FROM sessions WHERE $id IS NULL OR account_id = $id;", ("$id", (object?)accountId ?? DBNull.Value));
        command.ExecuteNonQuery();
        if (accountId == null)
        {
            command.CommandText = "DELETE FROM login_links;";
            command.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// Compte un appel, sans jamais dépasser la limite, même sous des appels simultanés. Une limite de 0 suspend le compte.
    /// </summary>
    public QuotaTake Take(long accountId, string month)
    {
        using var connection = database.Open();
        using var take = Command(connection, null, """
            INSERT INTO usage (account_id, month, calls) SELECT id, $month, 1 FROM accounts WHERE id = $id AND monthly_limit > 0
            ON CONFLICT (account_id, month) DO UPDATE SET calls = calls + 1
                WHERE calls < (SELECT monthly_limit FROM accounts WHERE id = $id)
            RETURNING calls;
            """, ("$id", accountId), ("$month", month));
        var calls = take.ExecuteScalar();
        using var limit = Command(connection, null, "SELECT monthly_limit FROM accounts WHERE id = $id;", ("$id", accountId));
        return limit.ExecuteScalar() is long value ? new QuotaTake(true, calls as long?, value) : new QuotaTake(false, null, 0);
    }

    /// <summary>Rend un appel que le service n'a pas su traiter, au mois où il avait été pris.</summary>
    public void GiveBack(long accountId, string month)
    {
        using var connection = database.Open();
        using var command = Command(connection, null, "UPDATE usage SET calls = calls - 1 WHERE account_id = $id AND month = $month AND calls > 0;",
            ("$id", accountId), ("$month", month));
        command.ExecuteNonQuery();
    }

    /// <summary>Prend un envoi sur la limite du jour, gardée en base : un redémarrage ne la remet pas à zéro.</summary>
    public bool TakeMail(int limit)
    {
        using var connection = database.Open();
        using var command = Command(connection, null, """
            INSERT INTO mail_days (day, links) VALUES ($day, 1) ON CONFLICT (day) DO UPDATE SET links = links + 1 WHERE links < $limit RETURNING links;
            """, ("$day", Day()), ("$limit", limit));
        return command.ExecuteScalar() != null;
    }

    public long MailsToday()
    {
        using var connection = database.Open();
        using var command = Command(connection, null, "SELECT links FROM mail_days WHERE day = $day;", ("$day", Day()));
        return command.ExecuteScalar() as long? ?? 0;
    }

    private string Day() => ApiKeys.Text(clock.GetUtcNow()).Substring(0, 10);

    public long Calls(long accountId)
    {
        using var connection = database.Open();
        using var command = Command(connection, null, "SELECT calls FROM usage WHERE account_id = $id AND month = $month;",
            ("$id", accountId), ("$month", Month(clock.GetUtcNow())));
        return command.ExecuteScalar() as long? ?? 0;
    }

    /// <summary>
    /// Supprime un compte, ses clés, ses sessions et ses liens. Le nombre d'appels du mois reste sous une empreinte
    /// illisible, avec la limite : recréer son compte ne remet pas le compteur à zéro et ne lève pas une suspension.
    /// </summary>
    public bool Delete(long id)
    {
        var account = Find(id);
        if (account == null)
            return false;

        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        Remove(connection, transaction, account);

        // Noté avant de valider : si la base est un jour restaurée d'une copie, ce compte sera de nouveau supprimé.
        // Si la validation échoue, la note est retirée : un compte gardé ne doit pas disparaître au prochain démarrage.
        using var notes = new FileStream(DeletedPath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
        var length = notes.Seek(0, SeekOrigin.End);
        notes.Write(Encoding.UTF8.GetBytes($"{account.Id} {account.CreatedAt}\n"));
        notes.Flush(flushToDisk: true);
        try
        {
            transaction.Commit();
        }
        catch (SqliteException)
        {
            notes.SetLength(length);
            throw;
        }

        EmptyJournal(connection);
        return true;
    }

    /// <summary>Supprime de nouveau les comptes supprimés depuis la copie restaurée. Sans effet le reste du temps.</summary>
    public int ReplayDeletions()
    {
        if (!File.Exists(DeletedPath))
            return 0;

        var deleted = File.ReadLines(DeletedPath).ToHashSet(StringComparer.Ordinal);
        // La date évite de prendre un nouveau compte pour un ancien : après une restauration, un numéro peut resservir
        var back = List().Select(item => item.Account).Where(account => deleted.Contains($"{account.Id} {account.CreatedAt}")).ToList();
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        foreach (var account in back)
            Remove(connection, transaction, account);

        transaction.Commit();
        EmptyJournal(connection);
        return back.Count;
    }

    /// <summary>Efface ce qui a expiré.</summary>
    public void Clean()
    {
        var now = clock.GetUtcNow();
        using var connection = database.Open();
        using var command = Command(connection, null, """
            DELETE FROM login_links WHERE expires_at <= $now;
            DELETE FROM sessions WHERE expires_at <= $now;
            DELETE FROM past_accounts WHERE month < $month AND monthly_limit > 0;
            DELETE FROM usage WHERE month < $old;
            DELETE FROM mail_days WHERE day < $day;
            """, ("$now", Seconds(now)), ("$month", Month(now)), ("$old", Month(now.AddMonths(-13))), ("$day", Day()));
        command.ExecuteNonQuery();
        EmptyJournal(connection);
    }

    // Le journal d'écriture (-wal) garde les anciennes pages, donc une adresse supprimée, tant qu'il n'est pas vidé
    private static void EmptyJournal(SqliteConnection connection)
    {
        using var command = Command(connection, null, "PRAGMA wal_checkpoint(TRUNCATE);");
        command.ExecuteNonQuery();
    }

    public static string Month(DateTimeOffset date) => date.UtcDateTime.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    public static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SecretBytes));

    private static bool IsToken(string? text) => text?.Length == TokenLength;

    private bool Insert(SqliteConnection connection, SqliteTransaction transaction, string email, long monthlyLimit)
    {
        var now = clock.GetUtcNow();
        using var insert = Command(connection, transaction,
            """
            INSERT INTO accounts (email, created_at, monthly_limit)
            VALUES ($email, $now, COALESCE((SELECT monthly_limit FROM past_accounts WHERE email_hash = $hash), $limit)) ON CONFLICT (email) DO NOTHING;
            """,
            ("$email", email), ("$now", ApiKeys.Text(now)), ("$limit", monthlyLimit), ("$hash", EmailHash(email)));
        if (insert.ExecuteNonQuery() == 0)
            return false;

        using var usage = Command(connection, transaction, """
            INSERT INTO usage (account_id, month, calls)
            SELECT a.id, p.month, p.calls FROM accounts a JOIN past_accounts p ON p.email_hash = $hash AND p.month = $month WHERE a.email = $email;
            """, ("$hash", EmailHash(email)), ("$month", Month(now)), ("$email", email));
        usage.ExecuteNonQuery();
        return true;
    }

    private void Remove(SqliteConnection connection, SqliteTransaction transaction, Account account)
    {
        using var command = Command(connection, transaction, """
            INSERT INTO past_accounts (email_hash, month, calls, monthly_limit)
                SELECT $hash, $month, COALESCE((SELECT calls FROM usage WHERE account_id = $id AND month = $month), 0), monthly_limit FROM accounts WHERE id = $id
                ON CONFLICT (email_hash) DO UPDATE SET month = excluded.month, calls = excluded.calls, monthly_limit = excluded.monthly_limit;
            DELETE FROM api_keys WHERE account_id = $id;
            DELETE FROM login_links WHERE email = $email;
            DELETE FROM accounts WHERE id = $id;
            """, ("$hash", EmailHash(account.Email)), ("$id", account.Id), ("$email", account.Email), ("$month", Month(clock.GetUtcNow())));
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// Preuve qu'un appareil s'est déjà connecté à ce compte. Elle n'ouvre rien : elle permet seulement de demander un lien
    /// quand des inconnus ont épuisé les demandes pour cette adresse.
    /// </summary>
    public string DeviceProof(string email) => Base64Url.EncodeToString(EmailHash("appareil " + email));

    public bool IsKnownDevice(string? proof, string email)
    {
        return proof != null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(proof), Encoding.UTF8.GetBytes(DeviceProof(email)));
    }

    // Le secret est hors de la base, donc hors des copies : l'empreinte ne permet pas de retrouver une adresse en les essayant
    private byte[] EmailHash(string email)
    {
        var path = Path.Combine(database.DirectoryPath, "empreintes.key");
        if (!File.Exists(path))
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

            // Écrit à part puis renommé : un appel simultané ne lit jamais un secret à moitié écrit
            var draft = path + "." + Guid.NewGuid().ToString("N");
            using (var file = new FileStream(draft, options))
            {
                file.Write(RandomNumberGenerator.GetBytes(SecretBytes));
                file.Flush(flushToDisk: true);
            }

            try
            {
                File.Move(draft, path, overwrite: false);
            }
            catch (IOException) when (File.Exists(path))
            {
                File.Delete(draft);          // un autre appel vient de le créer
            }
        }

        // Un secret vide ou tronqué rendrait les empreintes calculables par tous
        var secret = File.ReadAllBytes(path);
        return secret.Length == SecretBytes
            ? HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(email))
            : throw new InvalidDataException("empreintes.key est abîmé : le supprimer pour en créer un autre.");
    }

    private Account? FindBy(string condition, object value)
    {
        using var connection = database.Open();
        using var command = Command(connection, null, $"SELECT id, email, created_at, monthly_limit FROM accounts WHERE {condition};", ("$value", value));
        using var reader = command.ExecuteReader();
        return reader.Read() ? Read(reader) : null;
    }

    private static Account Read(SqliteDataReader reader) => new(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3));

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    private static long Seconds(DateTimeOffset date) => date.ToUnixTimeSeconds();

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql, params (string Name, object Value)[] values)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in values)
            command.Parameters.AddWithValue(name, value);

        return command;
    }
}
