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
            Assert.Contains(DocsPage.Text(doc.Description), page);
        }

        Assert.DoesNotContain("<script", page);
        Assert.DoesNotMatch(" (src|style|onclick)=", page);
        Assert.DoesNotContain("<link", page);
        Assert.StartsWith("default-src 'none'", politique);
        var style = Regex.Match(page, "<style>(.*?)</style>", RegexOptions.Singleline).Groups[1].Value;
        var empreinte = Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(style)));
        Assert.Contains("'sha256-" + empreinte + "'", politique);

        var ancres = Regex.Matches(page, "href=\"#([^\"]+)\"").Select(lien => lien.Groups[1].Value).ToList();
        Assert.Equal(NombreDeRoutes + 3, ancres.Distinct().Count());          // plus : contenu, premier appel, erreurs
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

    private static async Task<(HttpResponseMessage Reponse, string Page)> Ouvrir(TestServer serveur, string adresse, string accepte = "text/html,*/*;q=0.8", string langue = "")
    {
        using var demande = new HttpRequestMessage(HttpMethod.Get, adresse);
        demande.Headers.TryAddWithoutValidation("Accept", accepte);
        if (langue.Length > 0)
            demande.Headers.TryAddWithoutValidation("Accept-Language", langue);

        var reponse = await serveur.Client.SendAsync(demande);
        return (reponse, await reponse.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/docs", "fr-FR,fr;q=0.9,en;q=0.8", "fr")]
    [InlineData("/docs", "de,en;q=0.5,fr;q=0.8", "fr")]
    [InlineData("/docs", "de", "en")]
    [InlineData("/docs", "", "en")]
    [InlineData("/docs?lang=en", "fr", "en")]
    [InlineData("/docs?lang=fr", "en", "fr")]
    [InlineData("/health?lang=<script>", "fr", "fr")]
    public async Task Une_page_suit_la_langue_demandee_puis_celle_du_navigateur(string adresse, string langue, string attendue)
    {
        await using var serveur = await TestServer.StartAsync();

        Assert.Contains($"<html lang=\"{attendue}\">", (await Ouvrir(serveur, adresse, langue: langue)).Page);
    }

    [Fact]
    public async Task La_page_docs_en_francais_decrit_chaque_route()
    {
        await using var serveur = await TestServer.StartAsync();

        var (_, page) = await Ouvrir(serveur, "/docs?lang=fr");

        Assert.All(serveur.Routes, route => Assert.Contains(DocsPage.Text(route.Doc.DescriptionFr), page));
        Assert.All(serveur.Routes, route => Assert.Contains($"id=\"{DocsPage.Anchor(route.Method, route.Pattern)}\"", page));
    }

    [Theory]
    [InlineData("*/*")]
    [InlineData("application/json")]
    [InlineData("")]
    public async Task Health_reste_en_JSON_pour_un_programme(string accepte)
    {
        await using var serveur = await TestServer.StartAsync();

        var (reponse, page) = await Ouvrir(serveur, "/health", accepte);

        Assert.Equal("application/json", reponse.Content.Headers.ContentType?.MediaType);
        Assert.Equal("ok", (string?)JsonNode.Parse(page)!["status"]);
    }

    [Fact]
    public async Task Health_dit_en_clair_que_tout_marche_ou_ce_qui_est_en_panne()
    {
        await using var serveur = await TestServer.StartAsync();

        var (reponse, page) = await Ouvrir(serveur, "/health", langue: "fr");
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Contains("<h1>Tout fonctionne</h1>", page);
        Assert.DoesNotContain("En panne", page);
        Assert.Contains("no-store", reponse.Headers.CacheControl!.ToString());
        Assert.StartsWith("default-src 'none'", reponse.Headers.GetValues("Content-Security-Policy").Single());

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var fichier in Directory.GetFiles(serveur.Options.DataDirectory)) File.Delete(fichier);
        (reponse, page) = await Ouvrir(serveur, "/health", langue: "fr");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, reponse.StatusCode);
        Assert.Contains("<h1>L’API est indisponible</h1>", page);
        Assert.Contains("En panne", page);
        Assert.Contains("<h1>The API is unavailable</h1>", (await Ouvrir(serveur, "/health", langue: "en")).Page);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Chaque_tuile_de_l_accueil_mene_a_une_route_et_toutes_les_routes_ont_la_leur(bool francais)
    {
        await using var serveur = await TestServer.StartAsync();

        var accueil = HomePage.Body(francais);

        var tuiles = Regex.Matches(accueil, "class=\"tile[^\"]*\" href=\"[^\"#]+#([^\"]+)\"").Select(tuile => tuile.Groups[1].Value);
        Assert.Equal(serveur.Routes.Select(route => DocsPage.Anchor(route.Method, route.Pattern)).Order(), tuiles.Order());
        Assert.DoesNotContain(" style=", accueil);
    }

    [Fact]
    public async Task La_racine_mene_a_la_documentation()
    {
        await using var serveur = await TestServer.StartAsync();

        Assert.Contains("<title>Tessera API documentation</title>", await serveur.Client.GetStringAsync("/"));
    }
}
