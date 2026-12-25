using System.Collections.Concurrent;
using Kalyxo.Tessera.Web.Accounts;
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

    public AccountStore Accounts => _app.Services.GetRequiredService<AccountStore>();

    public FakeClock Clock { get; private init; } = new();

    public FakeMail Mail { get; private init; } = new();

    public ApiKeys Keys => _app.Services.GetRequiredService<ApiKeys>();

    /// <summary>
    /// Contenu et droits de chaque fichier de données. Ceux que SQLite retire entre-temps (-wal, -shm) sont passés : il les
    /// supprime dès que la dernière connexion se ferme.
    /// </summary>
    public IReadOnlyList<(string Name, string Content, UnixFileMode? Mode)> Files()
    {
        var files = new List<(string, string, UnixFileMode?)>();
        foreach (var path in Directory.GetFiles(_directory))
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream, System.Text.Encoding.Latin1);
                files.Add((Path.GetFileName(path), reader.ReadToEnd(), OperatingSystem.IsWindows() ? null : File.GetUnixFileMode(stream.SafeFileHandle)));
            }
            catch (FileNotFoundException)
            {
                // Retiré par SQLite
            }
        }

        Assert.Contains(files, file => file.Item1 == "comptes.db");
        return files;
    }

    /// <summary>Tout ce que le service a écrit dans ses journaux.</summary>
    public string Logs => string.Join('\n', _logs);

    private readonly ConcurrentQueue<string> _logs;

    public HttpClient ClientWith(string key)
    {
        var client = new HttpClient { BaseAddress = Client.BaseAddress };
        client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer " + key);
        return client;
    }

    /// <summary>Navigateur sans script ni redirection automatique, avec ses cookies ; « origine » est ce qu'il annonce à l'envoi d'un formulaire.</summary>
    public HttpClient Browser(string? origine = Layout.Api)
    {
        var client = new HttpClient(new Visitor(origine) { InnerHandler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false } }) { BaseAddress = Client.BaseAddress };
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "fr");
        return client;
    }

    // Les cookies « Secure » ne partent pas en HTTP simple : le visiteur les tient lui-même, comme Caddy les verrait
    private sealed class Visitor(string? origine) : DelegatingHandler
    {
        private readonly Dictionary<string, string> _cookies = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_cookies.Count > 0)
                request.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", _cookies.Select(cookie => cookie.Key + "=" + cookie.Value)));
            if (origine != null && request.Method == HttpMethod.Post)
                request.Headers.TryAddWithoutValidation("Origin", origine);

            var response = await base.SendAsync(request, cancellationToken);
            if (response.Headers.TryGetValues("Set-Cookie", out var cookies))
            {
                foreach (var pair in cookies.Select(cookie => cookie.Split(';')[0].Split('=', 2)))
                {
                    if (pair[1].Length == 0)
                        _cookies.Remove(pair[0]);
                    else
                        _cookies[pair[0]] = pair[1];
                }
            }

            return response;
        }
    }

    public static async Task<TestServer> StartAsync(Action<WebApplication>? mapMore = null, Func<TesseraOptions, TesseraOptions>? options = null, string? restoreFrom = null, bool realMail = false)
    {
        var logs = new ConcurrentQueue<string>();
        var directory = Directory.CreateTempSubdirectory("tessera-test-").FullName;
        foreach (var file in restoreFrom == null ? [] : Directory.GetFiles(restoreFrom))
            File.Copy(file, Path.Combine(directory, Path.GetFileName(file)));

        var clock = new FakeClock();
        var mail = new FakeMail();
        var chosen = new TesseraOptions(directory, "http://127.0.0.1:0") { SignupsOpen = true };
        var app = TesseraApp.Build(options?.Invoke(chosen) ?? chosen, mapMore, builder =>
        {
            builder.Logging.AddProvider(new Collector(logs));
            builder.Services.AddSingleton<TimeProvider>(clock);
            if (!realMail)
                builder.Services.AddSingleton<IMailSender>(mail);
        });
        await app.StartAsync();
        return new TestServer(app, directory, logs) { Clock = clock, Mail = mail };
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    public sealed class FakeClock : TimeProvider
    {
        public TimeSpan Ahead { get; set; }

        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + Ahead;
    }

    /// <summary>Retient les messages au lieu de les envoyer.</summary>
    public sealed class FakeMail : IMailSender
    {
        private readonly ConcurrentQueue<MailMessage> _sent = new();

        public bool IsConfigured { get; set; } = true;

        public int Status { get; set; } = 200;

        public int Attempts { get; private set; }

        public IReadOnlyCollection<MailMessage> Sent => _sent;

        public Task<int> Send(MailMessage message, string id, CancellationToken stop)
        {
            Attempts++;
            if (Status == 200)
                _sent.Enqueue(message);
            return Task.FromResult(Status);
        }

        /// <summary>Attend le message suivant : l'envoi a lieu après la réponse.</summary>
        public async Task<MailMessage> Wait(int count = 1)
        {
            for (var i = 0; i < 200 && _sent.Count < count; i++)
                await Task.Delay(25);

            Assert.True(_sent.Count >= count, $"{_sent.Count} message(s) au lieu de {count}");
            return _sent.ElementAt(count - 1);
        }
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
