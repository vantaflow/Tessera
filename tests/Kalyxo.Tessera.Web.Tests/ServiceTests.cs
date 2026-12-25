using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Kalyxo.Tessera.Web.Tests;

public class ServiceTests
{
    public sealed record Demande(string Texte, int? Nombre = null);

    private static void RoutesDEssai(WebApplication app)
    {
        app.MapPost("/essai", (Demande demande) => Results.Ok(demande));
        app.MapGet("/panne", IResult () => throw new InvalidOperationException("détail interne à ne pas montrer"));
    }

    private static StringContent Json(string texte, string type = "application/json") => new(texte, Encoding.UTF8, type);

    private static async Task VerifierErreur(HttpResponseMessage reponse, HttpStatusCode statut, string code)
    {
        Assert.Equal(statut, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        using var corps = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync());
        Assert.Equal(code, corps.RootElement.GetProperty("code").GetString());
        Assert.Equal((int)statut, corps.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Health_rend_la_version_quand_la_base_repond()
    {
        await using var serveur = await TestServer.StartAsync();

        var sante = await serveur.Client.GetFromJsonAsync<HealthResponse>("/health");

        Assert.Equal(new HealthResponse("ok", TesseraApp.Version), sante);
        Assert.StartsWith("3.0.0", TesseraApp.Version);
        Assert.True(File.Exists(serveur.DatabasePath));
    }

    [Fact]
    public async Task Health_rend_503_quand_la_base_est_illisible()
    {
        await using var serveur = await TestServer.StartAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var suffixe in new[] { "-wal", "-shm" }) File.Delete(serveur.DatabasePath + suffixe);
        await File.WriteAllTextAsync(serveur.DatabasePath, new string('x', 4096));

        await VerifierErreur(await serveur.Client.GetAsync("/health"), HttpStatusCode.ServiceUnavailable, "unavailable");
    }

    [Theory]
    [InlineData("{")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]                                       // propriété obligatoire absente
    [InlineData("{\"texte\":null}")]
    [InlineData("{\"texte\":12}")]
    [InlineData("{\"texte\":\"a\",\"nombre\":\"1\"}")]        // nombre envoyé en texte
    [InlineData("{\"texte\":\"a\",\"inconnu\":1}")]
    [InlineData("{\"Texte\":\"a\"}")]
    [InlineData("{\"texte\":\"a\",\"texte\":\"b\"}")]
    public async Task Une_demande_mal_formee_rend_400(string corps)
    {
        await using var serveur = await TestServer.StartAsync(RoutesDEssai);

        await VerifierErreur(await serveur.Client.PostAsync("/essai", Json(corps)), HttpStatusCode.BadRequest, "invalid_request");
        Assert.Equal(HttpStatusCode.OK, (await serveur.Client.PostAsync("/essai", Json("{\"texte\":\"é\",\"nombre\":1}"))).StatusCode);
    }

    [Fact]
    public async Task Un_corps_trop_grand_ou_d_un_autre_type_est_refuse()
    {
        await using var serveur = await TestServer.StartAsync(RoutesDEssai);
        string Corps(int taille) => "{\"texte\":\"" + new string('a', taille - 12) + "\"}";

        Assert.Equal(HttpStatusCode.OK, (await serveur.Client.PostAsync("/essai", Json(Corps(TesseraApp.MaxBodySize)))).StatusCode);
        await VerifierErreur(await serveur.Client.PostAsync("/essai", Json(Corps(TesseraApp.MaxBodySize + 1))), HttpStatusCode.RequestEntityTooLarge, "too_large");
        await VerifierErreur(await serveur.Client.PostAsync("/essai", Json("{\"texte\":\"a\"}", "text/plain")), HttpStatusCode.UnsupportedMediaType, "unsupported_media_type");
    }

    [Fact]
    public async Task Une_route_ou_une_methode_inconnue_rend_une_erreur_au_meme_format()
    {
        await using var serveur = await TestServer.StartAsync(RoutesDEssai);

        await VerifierErreur(await serveur.Client.GetAsync("/nulle-part"), HttpStatusCode.NotFound, "not_found");
        await VerifierErreur(await serveur.Client.GetAsync("/essai"), HttpStatusCode.MethodNotAllowed, "method_not_allowed");
    }

    [Fact]
    public async Task Une_exception_imprevue_rend_500_sans_detail_interne()
    {
        await using var serveur = await TestServer.StartAsync(RoutesDEssai);

        var reponse = await serveur.Client.GetAsync("/panne");

        var corps = await reponse.Content.ReadAsStringAsync();
        await VerifierErreur(reponse, HttpStatusCode.InternalServerError, "internal_error");
        Assert.DoesNotContain("détail interne", corps);
        Assert.DoesNotContain("InvalidOperation", corps);
        Assert.False(reponse.Headers.Contains("Server"));
    }

    [Fact]
    public void Le_service_refuse_de_demarrer_et_nomme_ce_qui_manque()
    {
        var erreur = Assert.Throws<InvalidOperationException>(() => StartupChecks.Run(
            [("les données de langue (ICU)", () => false), ("présent", () => true), ("les fuseaux horaires (paquet tzdata)", () => false)]));

        Assert.Contains("les données de langue (ICU), les fuseaux horaires (paquet tzdata).", erreur.Message);
        Assert.DoesNotContain("présent", erreur.Message);
        StartupChecks.Run(StartupChecks.Required);
    }

    [Theory]
    [InlineData("http://0.0.0.0:0")]
    [InlineData("http://192.168.1.10:8800")]
    [InlineData("http://*:8800")]
    [InlineData("")]
    public void Le_service_refuse_d_ecouter_ailleurs_qu_en_local(string adresse)
    {
        Assert.Throws<InvalidOperationException>(() => TesseraApp.Build(new TesseraOptions(Path.GetTempPath(), adresse)));
    }

    [Fact]
    public async Task Une_base_supprimee_n_est_pas_recreee_vide_en_silence()
    {
        await using var serveur = await TestServer.StartAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var fichier in Directory.GetFiles(serveur.Options.DataDirectory)) File.Delete(fichier);

        await VerifierErreur(await serveur.Client.GetAsync("/health"), HttpStatusCode.ServiceUnavailable, "unavailable");
        Assert.False(File.Exists(serveur.DatabasePath));
    }

    [Fact]
    public async Task Une_base_supprimee_pendant_que_le_service_tourne_est_signalee()
    {
        // Windows refuse de supprimer un fichier ouvert : le cas n'y existe pas
        if (OperatingSystem.IsWindows())
            return;

        await using var serveur = await TestServer.StartAsync();
        Assert.Equal(HttpStatusCode.OK, (await serveur.Client.GetAsync("/health")).StatusCode);

        File.Delete(Path.Combine(serveur.Options.DataDirectory, "comptes.db"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await serveur.Client.GetAsync("/health")).StatusCode);
    }
}
