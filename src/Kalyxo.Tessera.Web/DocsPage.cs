using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// Page /docs, écrite par le serveur depuis les mêmes données que le document OpenAPI, en français ou en anglais.
/// Ni script, ni ressource extérieure.
/// </summary>
public static partial class DocsPage
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // Familles, dans l'ordre du menu, avec le début des adresses qu'elles regroupent
    private static readonly (string French, string English, string[] Prefixes)[] Families =
    [
        ("Valider", "Validate", ["/v1/iban", "/v1/bic", "/v1/vat", "/v1/phone"]),
        ("Connaître", "Look up", ["/v1/countries", "/v1/currencies"]),
        ("Encaisser", "Get paid", ["/v1/emv-qr"]),
        ("Calculer", "Calculate", ["/v1/amounts"]),
        ("Dater", "Dates", ["/v1/business-days", "/v1/time"]),
    ];

    public static void MapDocsPage(this WebApplication app)
    {
        var french = new Lazy<string>(() => Body(app.Services.GetRequiredService<EndpointDataSource>().DocumentedRoutes(), true));
        var english = new Lazy<string>(() => Body(app.Services.GetRequiredService<EndpointDataSource>().DocumentedRoutes(), false));
        app.MapGet("/docs", (HttpContext context) =>
        {
            var isFrench = Layout.IsFrench(context.Request);
            var head = new PageHead(isFrench, Section.Documentation, isFrench ? "Documentation de l’API Tessera" : "Tessera API documentation",
                "/docs?lang=fr", "/docs?lang=en");
            return Layout.Html(context, head, (isFrench ? french : english).Value);
        }).ExcludeFromDescription();
    }

    /// <summary>Ancre d'une route dans la page, par exemple « post-v1-iban-validate ».</summary>
    public static string Anchor(string method, string pattern)
    {
        return string.Join('-', (method + pattern).Split(['/', '{', '}'], StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
    }

    private static string Body(IReadOnlyList<(string Method, string Pattern, RouteDoc Doc)> routes, bool french)
    {
        var menu = new StringBuilder();
        var sections = new StringBuilder();
        foreach (var family in Families)
        {
            menu.Append("<h2>").Append(french ? family.French : family.English).Append("</h2><ul>");
            foreach (var (method, pattern, doc) in routes.Where(route => Array.Exists(family.Prefixes, route.Pattern.StartsWith)))
            {
                menu.Append("<li>").Append(Layout.Link("#" + Anchor(method, pattern), french ? doc.TitleFr : doc.Title)).Append("</li>");
                sections.Append(Route(method, pattern, doc, french));
            }

            menu.Append("</ul>");
        }

        return "<div class=\"w cols\"><nav class=\"side\" aria-label=\"Documentation\"><ul>"
            + Layout.Link("#start", french ? "Premier appel" : "First call").Li() + Layout.Link("#errors", french ? "Erreurs et limites" : "Errors and limits").Li()
            + $"</ul>{menu}</nav><main class=\"content\" id=\"content\">{(french ? IntroductionFr : Introduction)}{sections}</main></div>";
    }

    private static string Route(string method, string pattern, RouteDoc doc, bool french)
    {
        return $"<section class=\"member\" id=\"{Anchor(method, pattern)}\"><h2>{Layout.Encode(french ? doc.TitleFr : doc.Title)}</h2>"
            + $"<pre class=\"sig route\"><code>{method} {Layout.Encode(pattern)}</code></pre><p>{Text(french ? doc.DescriptionFr : doc.Description)}</p>"
            + "<div class=\"pair\">" + Panel(french ? "Demande" : "Request", Request(method, doc)) + Panel(french ? "Réponse" : "Response", Pretty(doc.Response)) + "</div></section>";
    }

    /// <summary>Texte d'une route, où un nom de champ est entre accents graves.</summary>
    public static string Text(string description) => Backquoted().Replace(Layout.Encode(description), "<code>$1</code>");

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex Backquoted();

    private static string Li(this string link) => "<li>" + link + "</li>";

    private static string Panel(string label, string code)
    {
        var colored = JsonKey().Replace(Layout.Encode(code), "<b>$1</b>:");
        return $"<div><h3>{label}</h3><pre class=\"panel\" tabindex=\"0\">{colored}</pre></div>";
    }

    [GeneratedRegex("(&quot;[A-Za-z0-9]+&quot;):")]
    private static partial Regex JsonKey();

    // Le corps seul, ou l'adresse pour une lecture : la commande complète est dans « Premier appel »
    private static string Request(string method, RouteDoc doc) => doc.Request == null ? $"{method} {doc.Path}" : Pretty(doc.Request);

    private static string Pretty(string json) => JsonNode.Parse(json)!.ToJsonString(Indented);

    /// <summary>Commande complète, montrée ici et à la création d'une clé.</summary>
    public const string FirstCall = $"""
        curl '{Layout.Api}/v1/bic/validate' \
          -H "Authorization: Bearer $TESSERA_KEY" \
          -H "Content-Type: application/json" \
          -d '{BicExample}'
        """;

    private const string BicExample = """{"bic": "BNPAFRPP"}""";

    private static readonly string Introduction = $"""
        <h1>API documentation</h1>
        <p class="lead">Version {TesseraApp.Version.Split('+')[0]}. For a code generator: <a href="/openapi/v1.json">OpenAPI document</a>.</p>
        <section class="member" id="start"><h2>First call</h2><p>Send your access key with every call, from your server only: a key placed in a mobile application or a web page can be extracted.</p>
        <pre class="panel" tabindex="0">{Layout.Encode(FirstCall)}</pre>
        <p>Requests and responses are JSON. <strong>Amounts and rates are strings</strong>, such as <code>"1000.50"</code>, so that no program rounds them. The values you send are neither stored nor logged.</p></section>
        <section class="member" id="errors"><h2>Errors and limits</h2><p>A wrong value is not an error: the answer is 200, with <code>"valid": false</code> and a <code>reason</code>. Errors have a stable <code>code</code>:</p>
        <div class="scroll"><table><thead><tr><th>Status</th><th>Code</th><th>Meaning</th></tr></thead><tbody>
        <tr><td>400</td><td><code>invalid_request</code></td><td>Malformed request, or value out of range: <code>errors</code> names the field.</td></tr>
        <tr><td>401</td><td><code>invalid_key</code></td><td>The key is missing, unknown or revoked.</td></tr>
        <tr><td>403</td><td><code>account_suspended</code></td><td>The account of this key is suspended. Write to us.</td></tr>
        <tr><td>404</td><td><code>not_found</code></td><td>Unknown route, country or currency.</td></tr>
        <tr><td>413</td><td><code>too_large</code></td><td>Body over {TesseraApp.MaxBodySize / 1024} KB.</td></tr>
        <tr><td>415</td><td><code>unsupported_media_type</code></td><td>The body is not JSON in UTF-8.</td></tr>
        <tr><td>429</td><td><code>rate_limited</code></td><td>Over {RequestGuard.PerSecond} calls per second ({RequestGuard.Burst} at once). Wait for the seconds given by <code>Retry-After</code>.</td></tr>
        <tr><td>429</td><td><code>quota_exceeded</code></td><td>The monthly quota of the account is used up. <code>Quota-Reset</code> gives the date it starts again.</td></tr>
        <tr><td>503</td><td><code>unavailable</code></td><td>The service is stopped or restarting. Try again in a moment.</td></tr>
        </tbody></table></div></section>
        """;

    private static readonly string IntroductionFr = $"""
        <h1>Documentation de l’API</h1>
        <p class="lead">Version {TesseraApp.Version.Split('+')[0]}. Pour un générateur de code : <a href="/openapi/v1.json">document OpenAPI</a>, en anglais.</p>
        <section class="member" id="start"><h2>Premier appel</h2><p>Envoyez votre clé d’accès à chaque appel, depuis votre serveur seulement : dans une application mobile ou une page web, une clé peut être extraite.</p>
        <pre class="panel" tabindex="0">{Layout.Encode(FirstCall)}</pre>
        <p>Demandes et réponses sont en JSON. <strong>Montants et taux sont du texte</strong>, comme <code>"1000.50"</code>, pour qu’aucun programme ne les arrondisse. Les valeurs que vous envoyez ne sont ni enregistrées, ni écrites dans les journaux.</p></section>
        <section class="member" id="errors"><h2>Erreurs et limites</h2><p>Une valeur fausse n’est pas une erreur : la réponse est 200, avec <code>"valid": false</code> et un motif, <code>reason</code>. Les erreurs portent un <code>code</code> stable :</p>
        <div class="scroll"><table><thead><tr><th>Statut</th><th>Code</th><th>Sens</th></tr></thead><tbody>
        <tr><td>400</td><td><code>invalid_request</code></td><td>Demande mal formée, ou valeur hors limites : <code>errors</code> nomme le champ.</td></tr>
        <tr><td>401</td><td><code>invalid_key</code></td><td>Clé absente, inconnue ou révoquée.</td></tr>
        <tr><td>403</td><td><code>account_suspended</code></td><td>Le compte de cette clé est suspendu. Écrivez-nous.</td></tr>
        <tr><td>404</td><td><code>not_found</code></td><td>Route, pays ou devise inconnus.</td></tr>
        <tr><td>413</td><td><code>too_large</code></td><td>Demande de plus de {TesseraApp.MaxBodySize / 1024} Ko.</td></tr>
        <tr><td>415</td><td><code>unsupported_media_type</code></td><td>La demande n’est pas du JSON en UTF-8.</td></tr>
        <tr><td>429</td><td><code>rate_limited</code></td><td>Plus de {RequestGuard.PerSecond} appels par seconde ({RequestGuard.Burst} d’un coup). Attendez le nombre de secondes donné par <code>Retry-After</code>.</td></tr>
        <tr><td>429</td><td><code>quota_exceeded</code></td><td>Le quota du mois est épuisé. <code>Quota-Reset</code> donne la date de remise à zéro.</td></tr>
        <tr><td>503</td><td><code>unavailable</code></td><td>Service arrêté ou en redémarrage. Réessayez dans un instant.</td></tr>
        </tbody></table></div></section>
        """;
}
