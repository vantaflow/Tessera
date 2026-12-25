using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Kalyxo.Tessera.Web.Tests;

public class DocumentationTests
{
    private const int NombreDeRoutes = 14;

    private static async Task<JsonNode> LireDocument(TestServer serveur)
    {
        return JsonNode.Parse(await serveur.Client.GetStringAsync("/openapi/v1.json"))!;
    }

    [Fact]
    public async Task Chaque_exemple_rend_exactement_la_reponse_documentee()
    {
        await using var serveur = await TestServer.StartAsync();
        var client = serveur.ClientWith(serveur.Keys.Create("exemples"));
        Assert.Equal(NombreDeRoutes, serveur.Routes.Count);

        foreach (var (methode, _, doc) in serveur.Routes)
        {
            using var demande = new HttpRequestMessage(new HttpMethod(methode), doc.Path);
            if (doc.Request != null)
                demande.Content = new StringContent(doc.Request, Encoding.UTF8, "application/json");

            var reponse = await client.SendAsync(demande);
            var corps = await reponse.Content.ReadAsStringAsync();

            Assert.True(reponse.StatusCode == HttpStatusCode.OK, doc.Title + " : " + corps);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(doc.Response), JsonNode.Parse(corps)), doc.Title + " : " + corps);
        }
    }

    [Fact]
    public async Task Le_document_OpenAPI_decrit_toutes_les_routes_v1_et_elles_seules()
    {
        await using var serveur = await TestServer.StartAsync();

        var document = await LireDocument(serveur);
        var decrites = document["paths"]!.AsObject()
            .SelectMany(chemin => chemin.Value!.AsObject().Select(operation => operation.Key.ToUpperInvariant() + " " + chemin.Key));

        Assert.Equal(serveur.AllRoutes.Where(route => route.Contains(" /v1")).Order(), decrites.Order());
        Assert.Equal(serveur.Routes.Select(route => route.Method + " " + route.Pattern).Order(), decrites.Order());
        Assert.Equal("bearer", (string?)document["components"]!["securitySchemes"]!["key"]!["scheme"]);
        Assert.NotNull(document["security"]);
    }

    [Fact]
    public async Task Le_document_OpenAPI_porte_l_exemple_et_les_erreurs_de_chaque_route()
    {
        await using var serveur = await TestServer.StartAsync();
        var document = await LireDocument(serveur);

        foreach (var (methode, chemin, doc) in serveur.Routes)
        {
            var operation = document["paths"]![chemin]![methode.ToLowerInvariant()]!;
            var reponses = operation["responses"]!;

            Assert.Equal(doc.Title, (string?)operation["summary"]);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(doc.Response), reponses["200"]!["content"]!["application/json"]!["example"]), chemin);
            Assert.All(new[] { "400", "401", "429" }, code => Assert.NotNull(reponses[code]));
            if (doc.Request != null)
                Assert.True(JsonNode.DeepEquals(JsonNode.Parse(doc.Request), operation["requestBody"]!["content"]!["application/json"]!["example"]), chemin);
        }

        Assert.NotNull(document["paths"]!["/v1/countries/{code}"]!["get"]!["responses"]!["404"]);
    }

    [Fact]
    public async Task La_page_docs_decrit_chaque_route_sans_script_ni_ressource_exterieure()
    {
        await using var serveur = await TestServer.StartAsync();

        var reponse = await serveur.Client.GetAsync("/docs");
        var page = await reponse.Content.ReadAsStringAsync();
        var politique = reponse.Headers.GetValues("Content-Security-Policy").Single();

        Assert.Equal("text/html", reponse.Content.Headers.ContentType?.MediaType);
        foreach (var (methode, chemin, doc) in serveur.Routes)
        {
            Assert.Contains(methode + " " + WebUtility.HtmlEncode(chemin) + "</code>", page);
            Assert.Contains(WebUtility.HtmlEncode(doc.Description), page);
        }

        Assert.DoesNotContain("<script", page);
        Assert.DoesNotMatch("(src|href)=\"(?!#|/openapi)", page);
        Assert.StartsWith("default-src 'none'", politique);
        var style = Regex.Match(page, "<style>(.*?)</style>", RegexOptions.Singleline).Groups[1].Value;
        var empreinte = Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(style)));
        Assert.Contains("'sha256-" + empreinte + "'", politique);

        var ancres = Regex.Matches(page, "href=\"#([^\"]+)\"").Select(lien => lien.Groups[1].Value).ToList();
        Assert.Equal(NombreDeRoutes, ancres.Distinct().Count());
        Assert.All(ancres, ancre => Assert.Contains("id=\"" + ancre + "\"", page));
    }

    [Fact]
    public async Task Le_document_OpenAPI_est_le_seul_servi_et_ne_change_pas_d_un_appel_a_l_autre()
    {
        await using var serveur = await TestServer.StartAsync();

        var premier = await serveur.Client.GetAsync("/openapi/v1.json");
        Assert.Equal("application/json", premier.Content.Headers.ContentType?.MediaType);
        Assert.Equal(await premier.Content.ReadAsStringAsync(), await serveur.Client.GetStringAsync("/openapi/v1.json?x=1"));
        Assert.Equal(HttpStatusCode.NotFound, (await serveur.Client.GetAsync("/openapi/v2.json")).StatusCode);
    }

    [Fact]
    public async Task Le_schema_d_erreur_publie_decrit_tous_les_champs_envoyes()
    {
        await using var serveur = await TestServer.StartAsync();
        var client = serveur.ClientWith(serveur.Keys.Create("erreurs"));
        var document = await LireDocument(serveur);
        var champs = document["components"]!["schemas"]!["ErrorResponse"]!["properties"]!.AsObject().Select(champ => champ.Key).ToList();

        var refus = await client.PostAsync("/v1/amounts/round", new StringContent("{\"amount\":\"x\",\"decimals\":2}", Encoding.UTF8, "application/json"));
        var envoyes = JsonNode.Parse(await refus.Content.ReadAsStringAsync())!.AsObject().Select(champ => champ.Key).ToList();

        Assert.Contains("code", envoyes);
        Assert.Contains("errors", envoyes);
        Assert.All(envoyes, champ => Assert.Contains(champ, champs));
        var reponses = document["paths"]!["/v1/amounts/round"]!["post"]!["responses"]!;
        Assert.All(new[] { "400", "401", "413", "415", "429" }, code => Assert.EndsWith("ErrorResponse",
            (string?)reponses[code]!["content"]!["application/problem+json"]!["schema"]!["$ref"]));
    }
}
