using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kalyxo.Tessera.Web.Tests;

/// <summary>
/// Le vrai service, sur un port libre et une base jetable : les limites de Kestrel sont donc éprouvées aussi.
/// </summary>
public sealed class TestServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly string _directory;

    private TestServer(WebApplication app, string directory, ConcurrentQueue<string> logs)
    {
        _logs = logs;
        _app = app;
        _directory = directory;
        Client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
    }

    public HttpClient Client { get; }

    public string DatabasePath => Path.Combine(_directory, "comptes.db");

    public TesseraOptions Options => new(_directory, "http://127.0.0.1:0");

    /// <summary>Routes documentées.</summary>
    public IReadOnlyList<(string Method, string Pattern, RouteDoc Doc)> Routes => _app.Services.GetRequiredService<EndpointDataSource>().DocumentedRoutes();

    /// <summary>Toutes les routes du service, sous la forme « MÉTHODE /chemin ».</summary>
    public IEnumerable<string> AllRoutes => _app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
        .Select(route => route.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods[0] + " " + route.RoutePattern.RawText);

    public ApiKeys Keys => _app.Services.GetRequiredService<ApiKeys>();

    /// <summary>Tout ce que le service a écrit dans ses journaux.</summary>
    public string Logs => string.Join('\n', _logs);

    private readonly ConcurrentQueue<string> _logs;

    public HttpClient ClientWith(string key)
    {
        var client = new HttpClient { BaseAddress = Client.BaseAddress };
        client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer " + key);
        return client;
    }

    public static async Task<TestServer> StartAsync(Action<WebApplication>? mapMore = null)
    {
        var logs = new ConcurrentQueue<string>();
        var directory = Directory.CreateTempSubdirectory("tessera-test-").FullName;
        var app = TesseraApp.Build(new TesseraOptions(directory, "http://127.0.0.1:0"), mapMore,
            builder => builder.Logging.AddProvider(new Collector(logs)));
        await app.StartAsync();
        return new TestServer(app, directory, logs);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    private sealed class Collector(ConcurrentQueue<string> logs) : ILoggerProvider, ILogger
    {
        public ILogger CreateLogger(string categoryName) => this;

        public void Dispose()
        {
            // Rien à libérer : la file appartient au serveur de test.
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            logs.Enqueue(formatter(state, exception) + exception);
        }
    }
}
