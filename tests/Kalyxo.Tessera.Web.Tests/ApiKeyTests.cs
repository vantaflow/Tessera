using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;

namespace Kalyxo.Tessera.Web.Tests;

public class ApiKeyTests
{
    private const string ValeurSoumise = "FR1420041010050500013M02606";

    public sealed record Demande(string Texte);

    private static Task<TestServer> Demarrer(Action? traitement = null)
    {
        return TestServer.StartAsync(app =>
        {
            app.MapPost("/v1/essai", (Demande demande) =>
            {
                traitement?.Invoke();
                return Results.Ok(demande);
            });
            app.MapPost("/v1/panne", IResult (Demande demande) => throw new InvalidOperationException(demande.Texte));
        });
    }

    private static StringContent Corps(string texte = ValeurSoumise) => new("{\"texte\":\"" + texte + "\"}", Encoding.UTF8, "application/json");

    private static (int Code, string Sortie, string Erreur) Commande(TesseraOptions options, bool root, params string[] args)
    {
        var sortie = new StringWriter();
        var erreur = new StringWriter();
        return (KeyCommands.Run(args, options, root, sortie, erreur), sortie.ToString(), erreur.ToString());
    }

    [Fact]
    public async Task Sans_cle_active_la_reponse_est_401_et_rien_n_est_execute()
    {
        var executions = 0;
        await using var serveur = await Demarrer(() => executions++);
        var cle = serveur.Keys.Create("test");
        string[] entetes =
        [
            "Bearer ", "Bearer x", "Bearer tsk_" + new string('A', 43), "Basic " + cle, cle, "Bearer " + cle + "x",
            "Bearer " + cle.ToUpperInvariant(), "Bearer " + cle.Substring(0, 46), "Bearer  " + cle,
        ];

        var sans = await serveur.Client.PostAsync("/v1/essai", Corps());
        Assert.Equal(HttpStatusCode.Unauthorized, sans.StatusCode);
        Assert.Equal("Bearer", sans.Headers.WwwAuthenticate.ToString());
        Assert.Contains("\"invalid_key\"", await sans.Content.ReadAsStringAsync());
        foreach (var entete in entetes)
        {
            using var demande = new HttpRequestMessage(HttpMethod.Post, "/v1/essai") { Content = Corps() };
            demande.Headers.TryAddWithoutValidation("Authorization", entete);
            Assert.Equal(HttpStatusCode.Unauthorized, (await serveur.Client.SendAsync(demande)).StatusCode);
        }

        // Le corps n'est pas lu, et une route qui n'existe pas ne se devine pas.
        Assert.Equal(HttpStatusCode.Unauthorized, (await serveur.Client.PostAsync("/v1/essai", new StringContent("{"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await serveur.Client.GetAsync("/v1/inconnue")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await serveur.Client.PostAsync("/V1/essai", Corps())).StatusCode);
        Assert.Equal(0, executions);
        Assert.Equal(HttpStatusCode.OK, (await serveur.ClientWith(cle).PostAsync("/v1/essai", Corps())).StatusCode);
        Assert.Equal(1, executions);
    }

    [Fact]
    public async Task Une_revocation_est_immediate()
    {
        await using var serveur = await Demarrer();
        var client = serveur.ClientWith(serveur.Keys.Create("à révoquer"));
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/v1/essai", Corps())).StatusCode);

        Assert.True(serveur.Keys.Revoke(1));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/v1/essai", Corps())).StatusCode);
        Assert.False(serveur.Keys.Revoke(1));
        Assert.False(serveur.Keys.Revoke(99));
    }

    [Fact]
    public async Task Une_cle_trop_bavarde_recoit_429_sans_gener_les_autres()
    {
        await using var serveur = await Demarrer();
        var bavarde = serveur.ClientWith(serveur.Keys.Create("bavarde"));
        var calme = serveur.ClientWith(serveur.Keys.Create("calme"));

        var reponses = await Task.WhenAll(Enumerable.Range(0, 100).Select(_ => bavarde.PostAsync("/v1/essai", Corps())));

        var acceptees = reponses.Count(r => r.StatusCode == HttpStatusCode.OK);
        var refusees = reponses.Where(r => r.StatusCode == HttpStatusCode.TooManyRequests).ToList();
        // 40 d'un coup, plus 20 par seconde écoulée pendant l'essai.
        Assert.InRange(acceptees, RequestGuard.Burst, RequestGuard.Burst + 2 * RequestGuard.PerSecond);
        Assert.Equal(100, acceptees + refusees.Count);
        Assert.All(refusees, r => Assert.InRange(r.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 5));
        Assert.Contains("\"rate_limited\"", await refusees[0].Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await calme.PostAsync("/v1/essai", Corps())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await serveur.Client.GetAsync("/health")).StatusCode);
    }

    [Fact]
    public async Task Les_commandes_creent_listent_et_revoquent_sans_jamais_reafficher_la_cle()
    {
        await using var serveur = await Demarrer();

        var creation = Commande(serveur.Options, false, "keys", "create", " Application caisse ");
        var cle = creation.Sortie.Trim();
        Assert.Equal(0, creation.Code);
        Assert.Matches("^tsk_[A-Za-z0-9_-]{43}$", cle);
        Assert.Equal(HttpStatusCode.OK, (await serveur.ClientWith(cle).PostAsync("/v1/essai", Corps())).StatusCode);

        var liste = Commande(serveur.Options, false, "keys", "list");
        Assert.Contains("1\t" + cle.Substring(0, 12) + "…\tApplication caisse\t", liste.Sortie);
        Assert.EndsWith("\tactive", liste.Sortie.TrimEnd());
        Assert.DoesNotContain(cle, liste.Sortie);

        Assert.Contains("plus jamais affichée", creation.Erreur);
        Assert.Equal(0, Commande(serveur.Options, false, "keys", "create", new string('a', 80)).Code);
        Assert.Equal(2, Commande(serveur.Options, false, "keys", "create", new string('a', 81)).Code);

        Assert.Contains("Clé 1 révoquée.", Commande(serveur.Options, false, "keys", "revoke", "1").Sortie);
        Assert.Contains("révoquée le", Commande(serveur.Options, false, "keys", "list").Sortie);
        Assert.Equal(2, Commande(serveur.Options, false, "keys", "revoke", "1").Code);
    }

    [Theory]
    [InlineData("keys")]
    [InlineData("keys", "create")]
    [InlineData("keys", "create", "  ")]
    [InlineData("keys", "create", "a\nb")]
    [InlineData("keys", "revoke", "un")]
    [InlineData("keys", "revoke", "-1")]
    [InlineData("autre")]
    public async Task Une_commande_mal_ecrite_rappelle_l_usage(params string[] args)
    {
        await using var serveur = await Demarrer();

        var (code, sortie, erreur) = Commande(serveur.Options, false, args);

        Assert.Equal(2, code);
        Assert.Empty(sortie);
        Assert.StartsWith("Usage", erreur);
        Assert.Empty(serveur.Keys.List());
    }

    [Fact]
    public async Task La_base_ne_contient_que_l_empreinte_et_n_est_lisible_que_par_son_proprietaire()
    {
        await using var serveur = await Demarrer();
        var cle = serveur.Keys.Create("test");

        Assert.NotEqual(cle, serveur.Keys.Create("test"));
        SqliteConnection.ClearAllPools();
        foreach (var fichier in Directory.GetFiles(serveur.Options.DataDirectory))
        {
            await using var flux = new FileStream(fichier, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var lecteur = new StreamReader(flux, Encoding.Latin1);
            Assert.DoesNotContain(cle.Substring(12), await lecteur.ReadToEndAsync());
            if (!OperatingSystem.IsWindows())
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(fichier));
        }
    }

    [Fact]
    public async Task La_ligne_de_commande_refuse_root_sans_toucher_a_la_base()
    {
        await using var serveur = await Demarrer();

        var (code, sortie, erreur) = Commande(serveur.Options, true, "keys", "create", "test");

        Assert.Equal(2, code);
        Assert.Empty(sortie);
        Assert.Contains("sudo -u tessera", erreur);
        Assert.Empty(serveur.Keys.List());
    }

    [Fact]
    public async Task Une_base_plus_recente_que_le_programme_reste_utilisable()
    {
        await using var serveur = await Demarrer();
        var cle = serveur.Keys.Create("test");
        var base2 = new Database(serveur.Options.DataDirectory);
        using (var connexion = base2.Open())
        using (var commande = connexion.CreateCommand())
        {
            commande.CommandText = "ALTER TABLE api_keys ADD COLUMN plan TEXT; PRAGMA user_version = 9;";
            commande.ExecuteNonQuery();
        }

        base2.Initialize();

        Assert.NotNull(new ApiKeys(base2).FindActive(cle));
        Assert.StartsWith("tsk_", new ApiKeys(base2).Create("autre"));
    }

    [Fact]
    public async Task Les_journaux_ne_contiennent_ni_cle_ni_valeur_soumise()
    {
        await using var serveur = await Demarrer();
        var cle = serveur.Keys.Create("test");
        var client = serveur.ClientWith(cle);
        var fausse = "tsk_" + new string('Z', 43);

        await client.PostAsync("/v1/essai", Corps());
        await client.PostAsync("/v1/panne", Corps());
        await client.PostAsync("/v1/essai", new StringContent("{\"" + ValeurSoumise + "\":1}", Encoding.UTF8, "application/json"));
        await client.PostAsync("/v1/essai", new StringContent("{\"texte\":\"" + ValeurSoumise, Encoding.UTF8, "application/json"));
        await client.GetAsync("/v1/" + ValeurSoumise + "?iban=" + ValeurSoumise);
        await client.SendAsync(new HttpRequestMessage(new HttpMethod(ValeurSoumise), "/v1/essai"));
        await serveur.ClientWith(fausse).PostAsync("/v1/essai", Corps());

        var journal = serveur.Logs;
        Assert.DoesNotContain(ValeurSoumise, journal);
        Assert.DoesNotContain(cle.Substring(12), journal);
        Assert.DoesNotContain("ZZZZ", journal);
        Assert.Matches("POST /v1/essai 200 [0-9]+ ms " + cle.Substring(0, 12), journal);
        Assert.Matches("POST /v1/panne 500 ", journal);
        Assert.Contains("Exception imprévue System.InvalidOperationException dans ", journal);
        Assert.Matches("POST /v1/essai 401 [0-9]+ ms -", journal);
        Assert.Matches("OTHER ", journal);
    }

    [Fact]
    public async Task Une_base_restauree_avec_des_droits_trop_larges_est_refermee()
    {
        if (OperatingSystem.IsWindows())
            return;

        await using var serveur = await Demarrer();
        File.SetUnixFileMode(serveur.DatabasePath, (UnixFileMode)0b110_100_100);

        new Database(serveur.Options.DataDirectory).Initialize();

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(serveur.DatabasePath));
    }

    [Fact]
    public void Une_base_qui_ne_s_ouvre_pas_donne_un_message_clair_au_lieu_d_une_panne()
    {
        // Un fichier à la place du dossier : même refus que pour un utilisateur sans droit, sur toutes les machines
        var fichier = Path.GetTempFileName();
        try
        {
            var erreurs = new StringWriter();

            Assert.Equal(2, KeyCommands.Run(["keys", "list"], new TesseraOptions(fichier, ""), false, TextWriter.Null, erreurs));
            Assert.Contains("sudo -u tessera", erreurs.ToString());
        }
        finally
        {
            File.Delete(fichier);
        }
    }
}
