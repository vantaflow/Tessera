using System.Diagnostics;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.Net.Http.Headers;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// Ce qui entoure chaque appel : journal, clé d'accès, limite de débit.
/// </summary>
public static partial class RequestGuard
{
    public const int Burst = 40;
    public const int PerSecond = 20;

    private const string Scheme = "Bearer ";
    private static readonly object KeyItem = new();
    private static readonly object RouteItem = new();

    /// <summary>Clé acceptée pour cet appel, ou null.</summary>
    public static ApiKey? KeyOf(HttpContext context) => context.Items[KeyItem] as ApiKey;

    /// <summary>
    /// Une ligne par appel : méthode, modèle de route, code, durée, début de la clé. Jamais l'adresse demandée, le
    /// corps, un en-tête ou l'adresse IP : ils peuvent contenir une donnée du client.
    /// </summary>
    public static void UseRequestLog(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Tessera.Requests");
        app.Use(async (context, next) =>
        {
            var start = Stopwatch.GetTimestamp();
            await next(context);
            var elapsed = (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            LogRequest(logger, KnownMethod(context.Request.Method), context.Items[RouteItem] as string ?? "-",
                context.Response.StatusCode, elapsed, (context.Items[KeyItem] as ApiKey)?.Prefix ?? "-");
        });
    }

    /// <summary>Exige une clé active sur tout ce qui commence par /v1, avant de lire la demande.</summary>
    public static void UseApiKeys(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            context.Items[RouteItem] = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
            if (!context.Request.Path.StartsWithSegments("/v1"))
            {
                await next(context);
                return;
            }

            var authorization = context.Request.Headers.Authorization;
            var key = authorization.Count == 1 && authorization[0]!.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase)
                ? context.RequestServices.GetRequiredService<ApiKeys>().FindActive(authorization[0]!.Substring(Scheme.Length))
                : null;
            if (key == null)
            {
                context.Response.Headers.WWWAuthenticate = "Bearer";
                await Problems.FromStatus(StatusCodes.Status401Unauthorized).ExecuteAsync(context);
                return;
            }

            context.Items[KeyItem] = key;
            await next(context);
        });
    }

    /// <summary>
    /// JSON s'écrit en UTF-8. Le cadre ne comprend ni « charset="utf-8" » entre guillemets, pourtant permis, ni un
    /// charset inconnu : il échouerait en 500.
    /// </summary>
    public static void UseUtf8Only(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (MediaTypeHeaderValue.TryParse(context.Request.ContentType, out var type) && type.Charset.HasValue)
            {
                if (!HeaderUtilities.RemoveQuotes(type.Charset).Equals("utf-8", StringComparison.OrdinalIgnoreCase))
                {
                    await Problems.FromStatus(StatusCodes.Status415UnsupportedMediaType).ExecuteAsync(context);
                    return;
                }

                context.Request.ContentType = type.MediaType.Value;
            }

            await next(context);
        });
    }

    /// <summary>
    /// Limite chaque compte à part, et chaque clé interne à part : un compte ne gagne rien à créer cinq clés.
    /// </summary>
    public static void AddKeyRateLimiter(this IServiceCollection services)
    {
        services.AddRateLimiter(limiter =>
        {
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                context.Items[KeyItem] is ApiKey key
                    ? RateLimitPartition.GetTokenBucketLimiter(Owner(key), _ => new TokenBucketRateLimiterOptions
                    {
                        TokenLimit = Burst,
                        TokensPerPeriod = PerSecond,
                        ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                        AutoReplenishment = true
                    })
                    : RateLimitPartition.GetNoLimiter(""));
            limiter.OnRejected = async (context, _) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = RetryAfter(context.Lease).ToString(CultureInfo.InvariantCulture);
                await Problems.FromStatus(StatusCodes.Status429TooManyRequests).ExecuteAsync(context.HttpContext);
            };
        });
    }

    private static string Owner(ApiKey key) => key.AccountId is { } account ? "compte " + account : "clé " + key.Id;

    private static int RetryAfter(RateLimitLease lease)
    {
        return lease.TryGetMetadata(MetadataName.RetryAfter, out var delay) ? Math.Max(1, (int)Math.Ceiling(delay.TotalSeconds)) : 1;
    }

    // La méthode est choisie par l'appelant : une valeur inconnue pourrait porter n'importe quel texte
    private static string KnownMethod(string method)
    {
        return HttpMethods.IsGet(method) || HttpMethods.IsPost(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method)
            || HttpMethods.IsPut(method) || HttpMethods.IsDelete(method) || HttpMethods.IsPatch(method) ? method.ToUpperInvariant() : "OTHER";
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Method} {Route} {Status} {Elapsed} ms {Key}")]
    private static partial void LogRequest(ILogger logger, string method, string route, int status, long elapsed, string key);
}
