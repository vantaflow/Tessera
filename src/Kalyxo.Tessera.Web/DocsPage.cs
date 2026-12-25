using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// Page /docs, écrite par le serveur depuis les mêmes données que le document OpenAPI. Ni script, ni ressource extérieure :
/// la politique de sécurité n'autorise que la feuille de style de la page, par son empreinte.
/// </summary>
public static class DocsPage
{
    private const string Style = """
        :root{--bg:#FAF9F6;--panel:#fff;--ink:#131419;--body:#3A3D47;--faint:#5B5D68;--line:#E4E1D8;--blue:#0F3AA8;--gold:#8A6516;--code:#F1EEE6}
        @media(prefers-color-scheme:dark){:root{--bg:#0A0B0F;--panel:#14161D;--ink:#F2F1EC;--body:#C7C8D0;--faint:#8A8D98;--line:#262933;--blue:#5B93FF;--gold:#C9A24B;--code:#1A1D26}}
        *{box-sizing:border-box}
        html{scroll-padding-top:1rem}
        body{margin:0;background:var(--bg);color:var(--body);font:16px/1.6 system-ui,-apple-system,"Segoe UI",Roboto,Arial,sans-serif}
        main{max-width:60rem;margin:0 auto;padding:2rem 1.25rem 4rem}
        h1,h2,h3{color:var(--ink);line-height:1.25}
        h2{margin:2.5rem 0 .75rem;padding-top:1.5rem;border-top:1px solid var(--line)}
        a{color:var(--blue)}
        a:focus-visible{outline:2px solid var(--gold);outline-offset:2px}
        code,pre{font:.9rem/1.5 ui-monospace,SFMono-Regular,Menlo,Consolas,monospace}
        code{background:var(--code);padding:.1em .35em;border-radius:4px}
        pre{margin:.35rem 0 1rem;padding:.9rem 1rem;background:var(--code);border-radius:6px;overflow-x:auto}
        pre code{padding:0;background:none}
        nav ul{list-style:none;margin:0;padding:0;columns:18rem}
        nav li{padding:.2rem 0;break-inside:avoid}
        .route{color:var(--gold);font-weight:600;background:none;padding:0}
        .label{margin:0;color:var(--faint);font-size:.85rem}
        table{width:100%;border-collapse:collapse}
        th,td{padding:.45rem .6rem;border-bottom:1px solid var(--line);text-align:left;vertical-align:top}
        """;

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly string SecurityPolicy =
        "default-src 'none'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'; style-src 'sha256-"
        + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Style))) + "'";

    public static void MapDocsPage(this WebApplication app)
    {
        var page = new Lazy<string>(() => Render(app.Services.GetRequiredService<EndpointDataSource>().DocumentedRoutes()));
        app.MapGet("/docs", (HttpContext context) =>
        {
            context.Response.Headers.ContentSecurityPolicy = SecurityPolicy;
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Content(page.Value, "text/html; charset=utf-8");
        }).ExcludeFromDescription();
    }

    private static string Render(IReadOnlyList<(string Method, string Pattern, RouteDoc Doc)> routes)
    {
        var html = new StringBuilder();
        html.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">")
            .Append("<title>Tessera API</title><style>").Append(Style).Append("</style></head><body><main>")
            .Append("<h1>Tessera API</h1><p>Version ").Append(Encode(TesseraApp.Version.Split('+')[0]))
            .Append(". Machine-readable description: <a href=\"/openapi/v1.json\">OpenAPI document</a>.</p>")
            .Append(Introduction)
            .Append("<nav aria-label=\"Routes\"><h2>Routes</h2><ul>");
        foreach (var (method, pattern, doc) in routes)
        {
            html.Append("<li><a href=\"#").Append(Anchor(method, pattern)).Append("\">").Append(Encode(doc.Title)).Append("</a></li>");
        }

        html.Append("</ul></nav>");
        foreach (var (method, pattern, doc) in routes)
        {
            html.Append("<section><h2 id=\"").Append(Anchor(method, pattern)).Append("\">").Append(Encode(doc.Title)).Append("</h2>")
                .Append("<p><code class=\"route\">").Append(method).Append(' ').Append(Encode(pattern)).Append("</code></p>")
                .Append("<p>").Append(Encode(doc.Description)).Append("</p>");
            Example(html, "Request", Command(method, doc));
            Example(html, "Response", Pretty(doc.Response));
            html.Append("</section>");
        }

        return html.Append("</main></body></html>").ToString();
    }

    private static readonly string Introduction = $"""
        <p>Send your access key with every call, from your server only: a key placed in a mobile application or a web page can be extracted.</p>
        <pre><code>Authorization: Bearer tsk_...</code></pre>
        <p>Requests and responses are JSON. <strong>Amounts and rates are strings</strong>, such as <code>"1000.50"</code>, so that no program rounds them. Nothing you send is stored or logged.</p>
        <table><thead><tr><th>Status</th><th>Code</th><th>Meaning</th></tr></thead><tbody>
        <tr><td>200</td><td></td><td>The request was handled. A value that is wrong gives <code>"valid": false</code> and a <code>reason</code>.</td></tr>
        <tr><td>400</td><td><code>invalid_request</code></td><td>Malformed request, or value out of range: <code>errors</code> names the field.</td></tr>
        <tr><td>401</td><td><code>invalid_key</code></td><td>The key is missing, unknown or revoked.</td></tr>
        <tr><td>404</td><td><code>not_found</code></td><td>Unknown route, country or currency.</td></tr>
        <tr><td>413, 415</td><td><code>too_large</code>, <code>unsupported_media_type</code></td><td>Body over {TesseraApp.MaxBodySize / 1024} KB, or not JSON.</td></tr>
        <tr><td>429</td><td><code>rate_limited</code></td><td>Over {RequestGuard.PerSecond} calls per second ({RequestGuard.Burst} at once). Wait for the seconds given by <code>Retry-After</code>.</td></tr>
        </tbody></table>
        """;

    private static void Example(StringBuilder html, string label, string code)
    {
        html.Append("<p class=\"label\">").Append(label).Append("</p><pre tabindex=\"0\"><code>").Append(Encode(code)).Append("</code></pre>");
    }

    private static string Command(string method, RouteDoc doc)
    {
        var command = $"curl {(method == "GET" ? "" : "-X " + method + " ")}'https://api.kalyxo.cc{doc.Path}' \\\n  -H \"Authorization: Bearer $TESSERA_KEY\"";
        return doc.Request == null
            ? command
            : command + $" \\\n  -H 'Content-Type: application/json' \\\n  -d '{Pretty(doc.Request)}'";
    }

    private static string Pretty(string json) => JsonNode.Parse(json)!.ToJsonString(Indented);

    private static string Anchor(string method, string pattern)
    {
        return string.Join('-', (method + pattern).Split(['/', '{', '}'], StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
    }

    private static string Encode(string text) => WebUtility.HtmlEncode(text);
}
