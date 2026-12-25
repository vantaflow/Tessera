using System.Net;
using System.Net.Sockets;

namespace Kalyxo.Tessera.Web.Accounts;

/// <summary>
/// Demandes de lien, comptées en mémoire. Un inconnu est borné par adresse et par origine. Un appareil qui s'est déjà connecté
/// à un compte a son propre droit pour ce compte : personne d'autre ne peut l'épuiser. Rien n'est écrit, et une adresse sans
/// compte est comptée comme les autres : la réponse ne dit pas si elle existe.
/// </summary>
public sealed class RequestLimits(TimeProvider clock)
{
    public const int PerEmailAndOrigin = 3;
    public const int PerOrigin = 10;
    public const int PerEmailAndDay = 10;
    public const int PerOriginAndDay = 20;
    public const int PerDevice = 5;
    public const int PerDeviceAndDay = 10;

    private const int MaxEntries = 20_000;
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    private readonly Dictionary<string, (TimeSpan Window, Queue<DateTimeOffset> Times)> _seen = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();

    /// <param name="email">Adresse, déjà normalisée.</param>
    /// <param name="origin">Origine de l'appel.</param>
    /// <param name="isKnownDevice">Vrai si cet appareil s'est déjà connecté à ce compte.</param>
    public bool Allow(string email, string origin, bool isKnownDevice = false)
    {
        lock (_lock)
        {
            var now = clock.GetUtcNow();
            if (isKnownDevice)
                return Take(now, ("d " + email, Hour, PerDevice), ("k " + email, Day, PerDeviceAndDay), ("q " + origin, Day, PerOriginAndDay));

            return Take(now, ($"p {email} {origin}", Hour, PerEmailAndOrigin), ("o " + origin, Hour, PerOrigin),
                ("j " + origin, Day, PerOriginAndDay), ("e " + email, Day, PerEmailAndDay));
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

    // Tout ou rien : une demande refusée n'use aucun autre droit
    private bool Take(DateTimeOffset now, params (string Key, TimeSpan Window, int Max)[] limits)
    {
        if (_seen.Count > MaxEntries)
            Forget(now);

        var counts = limits.Select(limit => (Times: Recent(limit.Key, now, limit.Window), limit.Max)).ToList();
        if (counts.Exists(count => count.Times.Count >= count.Max))
            return false;

        foreach (var (times, _) in counts)
            times.Enqueue(now);

        return true;
    }

    private Queue<DateTimeOffset> Recent(string key, DateTimeOffset now, TimeSpan window)
    {
        if (!_seen.TryGetValue(key, out var entry))
            _seen[key] = entry = (window, new Queue<DateTimeOffset>());

        while (entry.Times.TryPeek(out var oldest) && now - oldest >= window)
            entry.Times.Dequeue();

        return entry.Times;
    }

    // Table pleine : les plus anciennes entrées partent. Refuser tout le monde ferait de cette limite une arme.
    private void Forget(DateTimeOffset now)
    {
        var last = _seen.ToDictionary(entry => entry.Key, entry => entry.Value.Times.Count == 0 ? DateTimeOffset.MinValue : entry.Value.Times.Last());
        var expired = _seen.Where(entry => now - last[entry.Key] >= entry.Value.Window).Select(entry => entry.Key).ToList();
        foreach (var key in expired)
            _seen.Remove(key);

        if (_seen.Count <= MaxEntries / 2)
            return;

        foreach (var key in _seen.Keys.OrderBy(key => last[key]).Take(_seen.Count - MaxEntries / 2).ToList())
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
