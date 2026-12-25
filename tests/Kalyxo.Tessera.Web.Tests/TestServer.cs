using Microsoft.AspNetCore.Builder;

namespace Kalyxo.Tessera.Web.Tests;

/// <summary>
/// Le vrai service, sur un port libre et une base jetable : les limites de Kestrel sont donc éprouvées aussi.
/// </summary>
public sealed class TestServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly string _directory;

    private TestServer(WebApplication app, string directory)
    {
        _app = app;
        _directory = directory;
        Client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
    }

    public HttpClient Client { get; }

    public string DatabasePath => Path.Combine(_directory, "comptes.db");

    public static async Task<TestServer> StartAsync(Action<WebApplication>? mapMore = null)
    {
        var directory = Directory.CreateTempSubdirectory("tessera-test-").FullName;
        var app = TesseraApp.Build(new TesseraOptions(directory, "http://127.0.0.1:0"), mapMore);
        await app.StartAsync();
        return new TestServer(app, directory);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }
}
