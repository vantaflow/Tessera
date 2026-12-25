using System.Net;
using System.Net.Sockets;

namespace Kalyxo.Tessera.Web.Accounts;

/// <summary>
/// Demandes de lien, comptées en mémoire : trois par heure pour une adresse, dix pour une origine. Rien n'est écrit, et
/// une adresse sans compte est comptée comme les autres : la réponse ne dit pas si elle existe.
/// </summary>
public sealed class RequestLimits(TimeProvider clock)
{
    public const int PerEmail = 3;
    public const int PerOrigin = 10;

    private const int MaxEntries = 20_000;
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    private readonly Dictionary<string, Queue<DateTimeOffset>> _seen = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();

    public bool Allow(string email, string origin)
    {
        var now = clock.GetUtcNow();
        lock (_lock)
        {
            if (_seen.Count > MaxEntries)
                Forget(now);

            var byEmail = Recent("e " + email, now);
            var byOrigin = Recent("o " + origin, now);
            if (byEmail.Count >= PerEmail || byOrigin.Count >= PerOrigin || _seen.Count > MaxEntries)
                return false;

            byEmail.Enqueue(now);
            byOrigin.Enqueue(now);
            return true;
        }
    }

    /// <summary>
    /// Origine de l'appel : l'adresse posée par Caddy, seul à pouvoir joindre le service. Un abonné IPv6 dispose de tout un
    /// bloc /64 : c'est lui qui compte.
    /// </summary>
    public static string OriginOf(HttpContext context)
    {
        var forwarded = context.Request.Headers["X-Forwarded-For"].ToString().Split(',')[^1].Trim();
        if (!IPAddress.TryParse(forwarded, out var address))
            return "locale";

        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        return address.AddressFamily == AddressFamily.InterNetworkV6 ? Convert.ToHexString(address.GetAddressBytes(), 0, 8) : address.ToString();
    }

    private Queue<DateTimeOffset> Recent(string key, DateTimeOffset now)
    {
        if (!_seen.TryGetValue(key, out var times))
            _seen[key] = times = new Queue<DateTimeOffset>();

        while (times.TryPeek(out var oldest) && now - oldest >= Window)
            times.Dequeue();

        return times;
    }

    private void Forget(DateTimeOffset now)
    {
        foreach (var key in _seen.Where(entry => entry.Value.All(time => now - time >= Window)).Select(entry => entry.Key).ToList())
            _seen.Remove(key);
    }
}

/// <summary>Efface chaque heure les liens et les sessions expirés.</summary>
public sealed partial class AccountCleaner(AccountStore accounts, ILogger<AccountCleaner> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                accounts.Clean();
            }
            catch (Microsoft.Data.Sqlite.SqliteException exception)
            {
                LogFailure(logger, exception.SqliteErrorCode);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Ménage des comptes impossible : erreur SQLite {Code}")]
    private static partial void LogFailure(ILogger logger, int code);
}
