using System.Reflection;
using System.Text.Json.Serialization;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// Assemble le service. Les tests lancent le même assemblage sur un port libre.
/// </summary>
public static class TesseraApp
{
    public const int MaxBodySize = 16 * 1024;

    public static string Version { get; } =
        typeof(TesseraApp).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    /// <param name="options">Réglages.</param>
    /// <param name="mapMore">Routes ajoutées par les tests.</param>
    /// <param name="configure">Services ajoutés par les tests.</param>
    public static WebApplication Build(TesseraOptions options, Action<WebApplication>? mapMore = null, Action<WebApplicationBuilder>? configure = null)
    {
        StartupChecks.Run(StartupChecks.Required);

        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions { ApplicationName = typeof(TesseraApp).Assembly.GetName().Name });
        builder.WebHost.UseKestrelCore().UseUrls(options.Url).ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = MaxBodySize;
        });

        // Les messages du cadre peuvent citer une valeur reçue : seuls les nôtres et ses avertissements de démarrage sortent
        builder.Logging.AddSimpleConsole(console => console.SingleLine = true);
        builder.Logging.AddFilter("Microsoft", LogLevel.None);
        builder.Logging.AddFilter("Microsoft.Hosting.Lifetime", LogLevel.Information);

        builder.Services.AddRouting();
        builder.Services.AddKeyRateLimiter();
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
        configure?.Invoke(builder);

        var app = builder.Build();
        app.UseRequestLog();
        app.UseExceptionHandler(new ExceptionHandlerOptions { ExceptionHandler = Problems.WriteException });
        app.UseStatusCodePages(pages => Problems.FromStatus(pages.HttpContext.Response.StatusCode).ExecuteAsync(pages.HttpContext));

        app.UseRouting();
        app.UseApiKeys();
        app.UseRateLimiter();

        app.MapGet("/health", Health);
        mapMore?.Invoke(app);
        return app;
    }

    private static IResult Health(Database database)
    {
        return database.IsReachable()
            ? Results.Ok(new HealthResponse("ok", Version))
            : Problems.FromStatus(StatusCodes.Status503ServiceUnavailable);
    }
}

/// <summary>État du service.</summary>
public sealed record HealthResponse(string Status, string Version);
