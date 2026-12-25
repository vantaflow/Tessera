using System.Reflection;
using System.Text.Json.Serialization;
using Kalyxo.Tessera.Web.Accounts;
using Kalyxo.Tessera.Web.Endpoints;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// Assemble le service. Les tests lancent le même assemblage sur un port libre.
/// </summary>
public static class TesseraApp
{
    public const int MaxBodySize = 16 * 1024;

    // Le serveur héberge d'autres sites : une avalanche d'appels ne doit pas prendre toutes ses ressources
    private const int MaxConnections = 200;

    public static string Version { get; } =
        typeof(TesseraApp).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    /// <param name="options">Réglages.</param>
    /// <param name="mapMore">Routes ajoutées par les tests.</param>
    /// <param name="configure">Services ajoutés par les tests.</param>
    public static WebApplication Build(TesseraOptions options, Action<WebApplication>? mapMore = null, Action<WebApplicationBuilder>? configure = null)
    {
        StartupChecks.Run(StartupChecks.Required);

        // Le service parle en HTTP simple : c'est Caddy, sur la même machine, qui chiffre
        if (!Uri.TryCreate(options.Url, UriKind.Absolute, out var url) || !url.IsLoopback)
            throw new InvalidOperationException("TESSERA_URL doit être une adresse locale, comme http://127.0.0.1:8800.");

        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions { ApplicationName = typeof(TesseraApp).Assembly.GetName().Name });
        builder.WebHost.UseKestrelCore().UseUrls(options.Url).ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = MaxBodySize;
            kestrel.Limits.MaxConcurrentConnections = MaxConnections;
        });

        // Les messages du cadre peuvent citer une valeur reçue : seuls les nôtres et ses avertissements de démarrage sortent
        builder.Logging.AddSimpleConsole(console => console.SingleLine = true);
        builder.Logging.AddFilter("Microsoft", LogLevel.None);
        builder.Logging.AddFilter("Microsoft.Hosting.Lifetime", LogLevel.Information);

        builder.Services.AddRouting();
        builder.Services.AddKeyRateLimiter();
        builder.Services.AddRouteDocs();
        builder.Services.AddProblemDetails();
        builder.Services.Configure<RouteHandlerOptions>(routes => routes.ThrowOnBadRequest = true);
        builder.Services.ConfigureHttpJsonOptions(json =>
        {
            json.SerializerOptions.PropertyNameCaseInsensitive = false;
            json.SerializerOptions.AllowDuplicateProperties = false;
            json.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
            json.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
            json.SerializerOptions.RespectNullableAnnotations = true;
            json.SerializerOptions.RespectRequiredConstructorParameters = true;
            json.SerializerOptions.Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
        });

        var database = new Database(options.DataDirectory);
        database.Initialize();
        builder.Services.AddSingleton(database);
        builder.Services.AddSingleton<ApiKeys>();
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddAccounts();
        configure?.Invoke(builder);

        var app = builder.Build();
        app.Services.GetRequiredService<AccountStore>().ReplayDeletions();
        app.UseRequestLog();
        app.UseQuotaRefund();
        app.UseExceptionHandler(new ExceptionHandlerOptions { ExceptionHandler = Problems.WriteException });
        app.UseStatusCodePages(pages => Problems.FromStatusFor(pages.HttpContext, pages.HttpContext.Response.StatusCode).ExecuteAsync(pages.HttpContext));

        app.UseRouting();
        app.UseApiKeys();
        app.UseRateLimiter();
        app.UseUtf8Only();
        app.UseQuota();
        app.UseAccountForms();

        app.MapGet("/", () => Results.Redirect("/docs")).ExcludeFromDescription();
        app.MapGet("/health", Health).ExcludeFromDescription();
        app.MapOpenApiDocument();
        app.MapDocsPage();
        app.MapAccounts();
        var api = app.MapGroup("/v1");
        api.MapValidation();
        api.MapReference();
        api.MapPayments();
        api.MapDates();
        mapMore?.Invoke(app);
        return app;
    }

    private static IResult Health(Database database, HttpContext context)
    {
        var isHealthy = database.IsReachable();
        if (HealthPage.IsAskedBy(context.Request))
            return HealthPage.Write(context, isHealthy);

        context.Response.Headers.Vary = "Accept, Accept-Language";
        return isHealthy
            ? Results.Ok(new HealthResponse("ok", Version))
            : Problems.FromStatus(StatusCodes.Status503ServiceUnavailable);
    }
}

/// <summary>État du service.</summary>
public sealed record HealthResponse(string Status, string Version);
