using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Kalyxo.Tessera.Web.Accounts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;

namespace Kalyxo.Tessera.Web.Tests;

public class AccountTests
{
    private const string Awa = "awa@exemple.com";
    private const string Bob = "bob@exemple.com";

    private static FormUrlEncodedContent Formulaire(params (string Nom, string Valeur)[] champs)
    {
        return new FormUrlEncodedContent(champs.Select(champ => new KeyValuePair<string, string>(champ.Nom, champ.Valeur)));
    }

    private static async Task<(HttpStatusCode Statut, string Page)> Lire(Task<HttpResponseMessage> demande)
    {
        var reponse = await demande;
        return (reponse.StatusCode, await reponse.Content.ReadAsStringAsync());
    }

    private static string Jeton(string texte) => Regex.Match(texte, "jeton=([A-Za-z0-9_-]{43})").Groups[1].Value;

    private static async Task<HttpClient> Connecter(TestServer serveur, string adresse)
    {
        if (serveur.Accounts.Find(adresse) == null)
            serveur.Accounts.Create(adresse);
        var navigateur = serveur.Browser();
        var reponse = await navigateur.PostAsync("/compte/connexion", Formulaire(("jeton", serveur.Accounts.CreateLink(adresse)!)));
        Assert.Equal(HttpStatusCode.SeeOther, reponse.StatusCode);
        return navigateur;
    }

    private static async Task<string> CreerCle(HttpClient navigateur, string nom = "Site")
    {
        var (_, accueil) = await Lire(navigateur.GetAsync("/compte"));
        var formulaire = Regex.Match(accueil, "name=\"formulaire\" value=\"([^\"]+)\"").Groups[1].Value;
        var (statut, page) = await Lire(navigateur.PostAsync("/compte/cles", Formulaire(("nom", nom), ("formulaire", formulaire))));
        Assert.Equal(HttpStatusCode.OK, statut);
        return Regex.Match(page, "tsk_[A-Za-z0-9_-]{43}").Value;
    }

    private static Task<HttpResponseMessage> Appeler(HttpClient client) => client.GetAsync("/v1/countries/SN");

    [Theory]
    [InlineData(" Awa@Exemple.COM ", "awa@exemple.com")]
    [InlineData("awa+test@exemple.com", "awa+test@exemple.com")]
    [InlineData("awa@exémple.com", "awa@xn--exmple-cva.com")]
    [InlineData("awa@exemple", null)]
    [InlineData("awa", null)]
    [InlineData("@exemple.com", null)]
    [InlineData("awa@exemple.com\nBcc: bob@exemple.com", null)]
    [InlineData("awa bob@exemple.com", null)]
    [InlineData("a..b@exemple.com", null)]
    [InlineData("\"awa\"@exemple.com", null)]
    [InlineData("awa@exemple.12", null)]
    [InlineData("awa@-exemple.com", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Une_adresse_a_une_seule_ecriture(string? saisie, string? attendue)
    {
        Assert.Equal(attendue, EmailAddress.Normalize(saisie));
    }

    [Fact]
    public async Task Le_parcours_complet_mene_a_un_premier_appel()
    {
        await using var serveur = await TestServer.StartAsync();
        var navigateur = serveur.Browser();

        var (statut, page) = await Lire(navigateur.PostAsync("/compte/lien", Formulaire(("email", " Awa@Exemple.com"))));
        Assert.Equal(HttpStatusCode.OK, statut);
        Assert.Contains("Regardez vos e-mails", page);
        var message = await serveur.Mail.Wait();
        Assert.Equal(Awa, message.To);
        var lien = Regex.Match(message.Text, "https://api\\.kalyxo\\.cc(/compte/connexion\\?\\S+)").Groups[1].Value;

        // Un antivirus ouvre le lien plusieurs fois avant son destinataire : rien n'est consommé, aucun compte n'est créé
        for (var i = 0; i < 3; i++)
            Assert.Contains("Vous allez ouvrir le compte de <strong>" + Awa, (await Lire(serveur.Browser().GetAsync(lien))).Page);
        Assert.Null(serveur.Accounts.Find(Awa));

        var connexion = await navigateur.PostAsync("/compte/connexion", Formulaire(("jeton", Jeton(lien))));
        Assert.Equal((HttpStatusCode.SeeOther, "/compte?lang=fr"), (connexion.StatusCode, connexion.Headers.Location?.ToString()));
        var cookie = connexion.Headers.GetValues("Set-Cookie").First();
        Assert.Matches("^__Host-tessera-appareil=[A-Za-z0-9_-]{43}; max-age=31536000; path=/; secure; samesite=lax; httponly$", connexion.Headers.GetValues("Set-Cookie").Last());
        Assert.Matches("^__Host-tessera=[A-Za-z0-9_-]{43}; max-age=2592000; path=/; secure; samesite=lax; httponly$", cookie);
        Assert.Contains("Vous n’avez pas encore de clé", (await Lire(navigateur.GetAsync("/compte"))).Page);

        var cle = await CreerCle(navigateur, "Boutique <b>");
        Assert.Equal(HttpStatusCode.OK, (await Appeler(serveur.ClientWith(cle))).StatusCode);
        var (_, accueil) = await Lire(navigateur.GetAsync("/compte"));
        Assert.Contains("Boutique &lt;b&gt;", accueil);
        Assert.Contains("<strong>1</strong> appel sur 1\u00A0000", accueil);
        Assert.DoesNotContain(cle, accueil);

        Assert.Equal(HttpStatusCode.Gone, (await navigateur.PostAsync("/compte/connexion", Formulaire(("jeton", Jeton(lien))))).StatusCode);
        await navigateur.PostAsync("/compte/deconnexion", Formulaire(("x", "1")));
        Assert.Contains("Recevoir un lien", (await Lire(navigateur.GetAsync("/compte"))).Page);
    }

    [Fact]
    public async Task Un_lien_utilise_deux_fois_en_meme_temps_n_ouvre_qu_une_session()
    {
        await using var serveur = await TestServer.StartAsync();
        for (var tour = 0; tour < 10; tour++)
        {
            var jeton = serveur.Accounts.CreateLink(Awa, true);
            var sessions = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => serveur.Accounts.UseLink(jeton, true))));
            Assert.Single(sessions, session => session != null);
        }

        Assert.Single(serveur.Accounts.List());
    }

    [Fact]
    public async Task Un_lien_ou_une_session_perimes_ou_inconnus_ne_valent_rien()
    {
        await using var serveur = await TestServer.StartAsync();
        var jeton = serveur.Accounts.CreateLink(Awa, true);
        serveur.Clock.Ahead = TimeSpan.FromMinutes(14);
        Assert.Equal(Awa, serveur.Accounts.PeekLink(jeton));
        serveur.Clock.Ahead = TimeSpan.FromMinutes(15);
        Assert.Null(serveur.Accounts.PeekLink(jeton));
        Assert.Null(serveur.Accounts.UseLink(jeton, true));
        foreach (var faux in new[] { null, "", "x", new string('A', 43), jeton + "A" })
        {
            Assert.Null(serveur.Accounts.UseLink(faux, true));
            Assert.Null(serveur.Accounts.FindBySession(faux));
        }

        var session = serveur.Accounts.UseLink(serveur.Accounts.CreateLink(Awa, true), true);
        Assert.Equal(Awa, serveur.Accounts.FindBySession(session)?.Email);
        serveur.Clock.Ahead += TimeSpan.FromDays(30);
        Assert.Null(serveur.Accounts.FindBySession(session));
        serveur.Accounts.Clean();
        Assert.Equal(0, Compter(serveur, "SELECT (SELECT COUNT(*) FROM sessions) + (SELECT COUNT(*) FROM login_links);"));
    }

    private static long Compter(TestServer serveur, string requete)
    {
        using var connexion = new Database(serveur.Options.DataDirectory).Open();
        using var commande = connexion.CreateCommand();
        commande.CommandText = requete;
        return (long)commande.ExecuteScalar()!;
    }

    [Fact]
    public async Task Une_adresse_connue_ou_inconnue_recoit_la_meme_reponse()
    {
        await using var serveur = await TestServer.StartAsync(options: options => options with { SignupsOpen = false });
        serveur.Accounts.Create(Awa);

        for (var essai = 1; essai <= 4; essai++)
        {
            var connue = await Lire(serveur.Browser().PostAsync("/compte/lien", Formulaire(("email", Awa))));
            var inconnue = await Lire(serveur.Browser().PostAsync("/compte/lien", Formulaire(("email", Bob))));
            Assert.Equal(essai <= 3 ? HttpStatusCode.OK : HttpStatusCode.TooManyRequests, connue.Statut);
            Assert.Equal(connue.Statut, inconnue.Statut);
            Assert.Equal(connue.Page, inconnue.Page.Replace(Bob, Awa));
        }

        await serveur.Mail.Wait(3);
        Assert.All(serveur.Mail.Sent, message => Assert.Equal(Awa, message.To));
        Assert.Null(serveur.Accounts.Find(Bob));
    }

    [Fact]
    public async Task Inscriptions_fermees_un_lien_d_avant_ne_cree_pas_de_compte()
    {
        await using var serveur = await TestServer.StartAsync(options: options => options with { SignupsOpen = false });
        Assert.Null(serveur.Accounts.CreateLink(Bob));
        var avant = serveur.Accounts.CreateLink(Bob, true)!;

        Assert.Contains("inscriptions ne sont pas ouvertes", (await Lire(serveur.Browser().GetAsync("/compte"))).Page);
        foreach (var demande in new[] { serveur.Browser().GetAsync("/compte/connexion?lang=fr&jeton=" + avant), serveur.Browser().PostAsync("/compte/connexion", Formulaire(("jeton", avant))) })
        {
            var (statut, page) = await Lire(demande);
            Assert.Equal(HttpStatusCode.Forbidden, statut);
            Assert.Contains("inscriptions ne sont pas ouvertes", page);
        }

        Assert.Null(serveur.Accounts.Find(Bob));
    }

    [Fact]
    public async Task Les_envois_sont_limites_par_origine_et_par_jour_avec_une_part_pour_les_clients()
    {
        await using var serveur = await TestServer.StartAsync();
        async Task<HttpStatusCode> Demander(string adresse, string origine)
        {
            using var demande = new HttpRequestMessage(HttpMethod.Post, "/compte/lien") { Content = Formulaire(("email", adresse)) };
            demande.Headers.TryAddWithoutValidation("X-Forwarded-For", origine);
            return (await serveur.Browser().SendAsync(demande)).StatusCode;
        }

        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.OK, await Demander($"a{i}@exemple.com", $"2001:db8:1:2::{i}"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Demander("a10@exemple.com", "2001:db8:1:2:ffff::1"));
        Assert.Equal(HttpStatusCode.OK, await Demander("a11@exemple.com", "2001:db8:1:3::1"));
        // Ce que l'appelant ajoute lui-même devant l'adresse posée par Caddy ne compte pas
        Assert.Equal(HttpStatusCode.TooManyRequests, await Demander("a12@exemple.com", "9.9.9.9, 2001:db8:1:2::7"));

        serveur.Accounts.Create(Awa);
        for (var i = 0; i < 80; i++)
            await Demander($"b{i}@exemple.com", $"10.0.{i}.1");
        await serveur.Mail.Wait(LinkMailer.PerDay - LinkMailer.ReservedForAccounts);
        Assert.Contains("inscriptions ne sont pas ouvertes", (await Lire(serveur.Browser().GetAsync("/compte"))).Page);
        await Demander(Awa, "10.1.0.1");
        Assert.Equal(Awa, (await serveur.Mail.Wait(LinkMailer.PerDay - LinkMailer.ReservedForAccounts + 1)).To);

        // Les 29 derniers vont aux clients, puis plus personne : la page le dit au lieu d'annoncer un lien
        for (var i = 1; i < LinkMailer.ReservedForAccounts; i++)
        {
            serveur.Accounts.Create($"client{i}@exemple.com");
            Assert.Equal(HttpStatusCode.OK, await Demander($"client{i}@exemple.com", $"10.2.{i}.1"));
        }

        await serveur.Mail.Wait(LinkMailer.PerDay);
        // Même réponse, sans envoi : la dire révélerait quels comptes existent. L'exploitant, lui, est prévenu.
        Assert.Equal(HttpStatusCode.OK, await Demander(Awa, "10.3.0.1"));
        Assert.False(serveur.Accounts.TakeMail(LinkMailer.PerDay));
        for (var i = 0; i < 200 && !serveur.Logs.Contains("Limite d'envois du jour atteinte"); i++)
            await Task.Delay(25);
        Assert.Contains("Limite d'envois du jour atteinte", serveur.Logs);
        Assert.Equal(LinkMailer.PerDay, serveur.Mail.Sent.Count);
        serveur.Clock.Ahead = TimeSpan.FromDays(1);
        Assert.Equal(HttpStatusCode.OK, await Demander("demain@exemple.com", "10.1.0.2"));
        Assert.Equal("demain@exemple.com", (await serveur.Mail.Wait(LinkMailer.PerDay + 1)).To);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Une_panne_d_envoi_ne_revele_pas_un_compte_et_va_au_journal(bool ouvertes)
    {
        await using var serveur = await TestServer.StartAsync(options: options => options with { SignupsOpen = ouvertes });
        serveur.Accounts.Create(Awa);
        serveur.Mail.Status = 401;
        await serveur.Browser().PostAsync("/compte/lien", Formulaire(("email", Awa)));
        for (var i = 0; i < 400 && !serveur.Logs.Contains("non envoyé"); i++)
            await Task.Delay(25);

        Assert.Equal(3, serveur.Mail.Attempts);
        Assert.Contains("Lien de connexion non envoyé : 401", serveur.Logs);
        Assert.Equal(HttpStatusCode.OK, (await serveur.Browser().PostAsync("/compte/lien", Formulaire(("email", Bob)))).StatusCode);

        // Rien n'est réglé : personne ne peut recevoir de lien, le dire à tous n'apprend rien
        serveur.Mail.IsConfigured = false;
        var (statut, page) = await Lire(serveur.Browser().PostAsync("/compte/lien", Formulaire(("email", Bob))));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, statut);
        Assert.Contains("La connexion est indisponible", page);
    }

    [Fact]
    public async Task Un_inconnu_ne_peut_ni_bloquer_un_client_ni_vider_la_reserve_du_jour()
    {
        await using var serveur = await TestServer.StartAsync(options: options => options with { SignupsOpen = false });
        serveur.Accounts.Create(Awa);
        var limites = new RequestLimits(serveur.Clock);

        for (var i = 0; i < 3; i++)
            Assert.True(limites.Allow(Awa, "pirate"));
        Assert.False(limites.Allow(Awa, "pirate"));
        Assert.True(limites.Allow(Awa, "chez Awa"));
        var acceptees = Enumerable.Range(0, 200).Count(i => limites.Allow(Awa, "relais " + i));
        Assert.Equal(RequestLimits.PerEmailAndDay - 4, acceptees);
        serveur.Clock.Ahead = TimeSpan.FromHours(23);
        Assert.False(limites.Allow(Awa, "encore"));
        serveur.Clock.Ahead = TimeSpan.FromHours(25);
        Assert.True(limites.Allow(Awa, "encore"));
    }

    [Fact]
    public async Task Un_appareil_deja_connecte_recoit_toujours_son_lien()
    {
        await using var serveur = await TestServer.StartAsync(options: options => options with { SignupsOpen = false });
        var chezAwa = await Connecter(serveur, Awa);
        await chezAwa.PostAsync("/compte/deconnexion", Formulaire(("x", "1")));

        // Un inconnu épuise les demandes pour cette adresse, et tous les envois du jour
        for (var i = 0; i < 4; i++)
            await serveur.Browser().PostAsync("/compte/lien", Formulaire(("email", Awa)));
        for (var i = 0; i < LinkMailer.PerDay; i++)
            serveur.Accounts.TakeMail(LinkMailer.PerDay);
        Assert.False(serveur.Accounts.TakeMail(LinkMailer.PerDay));
        var avant = serveur.Mail.Sent.Count;

        Assert.Equal(HttpStatusCode.TooManyRequests, (await serveur.Browser().PostAsync("/compte/lien", Formulaire(("email", Awa)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await chezAwa.PostAsync("/compte/lien", Formulaire(("email", Awa)))).StatusCode);
        Assert.Equal(Awa, (await serveur.Mail.Wait(avant + 1)).To);

        // La preuve ne vaut que pour ce compte
        Assert.False(serveur.Accounts.IsKnownDevice(serveur.Accounts.DeviceProof(Awa), Bob));
        Assert.False(serveur.Accounts.IsKnownDevice(null, Awa));
        Assert.False(serveur.Accounts.IsKnownDevice("", Awa));
        for (var i = 1; i < RequestLimits.PerDevice; i++)
            Assert.Equal(HttpStatusCode.OK, (await chezAwa.PostAsync("/compte/lien", Formulaire(("email", Awa)))).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await chezAwa.PostAsync("/compte/lien", Formulaire(("email", Awa)))).StatusCode);
    }

    [Fact]
    public void Un_appareil_connu_ne_vide_pas_les_envois_des_autres()
    {
        var horloge = new TestServer.FakeClock();
        var limites = new RequestLimits(horloge);
        int Demander(string adresse, string origine) => Enumerable.Range(0, 46).Count(_ =>
        {
            horloge.Ahead += TimeSpan.FromMinutes(30);
            return limites.Allow(adresse, origine, isKnownDevice: true);
        });

        Assert.Equal(RequestLimits.PerDeviceAndDay, Demander(Awa, "a"));
        horloge.Ahead += TimeSpan.FromDays(1);
        Assert.Equal(RequestLimits.PerOriginAndDay, Enumerable.Range(0, 60).Count(i => limites.Allow($"c{i}@exemple.com", "b", isKnownDevice: true)));
    }

    [Fact]
    public async Task Un_secret_abime_n_est_pas_utilise()
    {
        await using var serveur = await TestServer.StartAsync();
        var preuve = serveur.Accounts.DeviceProof(Awa);
        Assert.True(serveur.Accounts.IsKnownDevice(preuve, Awa));

        await File.WriteAllBytesAsync(Path.Combine(serveur.Options.DataDirectory, "empreintes.key"), []);

        Assert.Throws<InvalidDataException>(() => serveur.Accounts.DeviceProof(Awa));
    }

    [Fact]
    public void Remplir_la_memoire_des_limites_ne_bloque_personne()
    {
        var horloge = new TestServer.FakeClock();
        var limites = new RequestLimits(horloge);
        for (var i = 0; i < 40_000; i++)
            limites.Allow($"x{i}@exemple.com", "robot " + i / 10);

        Assert.True(limites.Allow(Awa, "chez Awa"));
        Assert.Equal(19, Enumerable.Range(0, 30).Count(i =>
        {
            horloge.Ahead += TimeSpan.FromMinutes(30);
            return limites.Allow($"y{i}@exemple.com", "chez Awa");
        }));
    }

    [Fact]
    public async Task Supprimer_son_compte_ne_leve_pas_une_suspension()
    {
        await using var serveur = await TestServer.StartAsync();
        serveur.Accounts.Create(Awa);
        serveur.Accounts.SetLimit(1, 0);
        serveur.Accounts.Delete(1);
        serveur.Clock.Ahead = TimeSpan.FromDays(400);
        serveur.Accounts.Clean();

        serveur.Accounts.UseLink(serveur.Accounts.CreateLink(Awa, true), true);

        Assert.Equal(0, serveur.Accounts.Find(Awa)!.MonthlyLimit);
    }

    [Fact]
    public async Task Le_quota_n_est_jamais_depasse_meme_sous_des_appels_simultanes()
    {
        await using var serveur = await TestServer.StartAsync();
        var compte = serveur.Accounts.Create(Awa, 25)!;
        var mois = AccountStore.Month(DateTimeOffset.UtcNow);

        var prises = await Task.WhenAll(Enumerable.Range(0, 100).Select(_ => Task.Run(() => serveur.Accounts.Take(compte.Id, mois))));

        Assert.Equal(25, prises.Count(prise => prise.Calls != null));
        Assert.Equal(25, serveur.Accounts.Calls(compte.Id));
    }

    [Fact]
    public async Task Le_quota_epuise_rend_429_avec_la_date_puis_repart_le_mois_suivant()
    {
        await using var serveur = await TestServer.StartAsync();
        var client = serveur.ClientWith(await CreerCle(await Connecter(serveur, Awa)));
        serveur.Accounts.SetLimit(1, 2);
        var debut = serveur.Clock.GetUtcNow();

        var premier = await Appeler(client);
        Assert.Equal(("2", "1"), (premier.Headers.GetValues("Quota-Limit").Single(), premier.Headers.GetValues("Quota-Remaining").Single()));
        await Appeler(client);
        var refus = await Appeler(client);

        Assert.Equal(HttpStatusCode.TooManyRequests, refus.StatusCode);
        Assert.Equal("quota_exceeded", (string?)JsonNode.Parse(await refus.Content.ReadAsStringAsync())!["code"]);
        Assert.Equal(ApiKeys.Text(Quota.NextMonth(debut)), refus.Headers.GetValues("Quota-Reset").Single());
        Assert.Equal("0", refus.Headers.GetValues("Quota-Remaining").Single());
        Assert.True(refus.Headers.RetryAfter!.Delta > TimeSpan.Zero);
        serveur.Clock.Ahead = Quota.NextMonth(debut) - debut + TimeSpan.FromMinutes(1);
        Assert.Equal(HttpStatusCode.OK, (await Appeler(client)).StatusCode);
    }

    [Fact]
    public async Task Une_limite_de_zero_suspend_le_compte_des_le_premier_appel()
    {
        await using var serveur = await TestServer.StartAsync();
        var navigateur = await Connecter(serveur, Awa);
        var client = serveur.ClientWith(await CreerCle(navigateur));
        serveur.Accounts.SetLimit(1, 0);

        var refus = await Appeler(client);
        Assert.Equal(HttpStatusCode.Forbidden, refus.StatusCode);
        Assert.Contains("\"account_suspended\"", await refus.Content.ReadAsStringAsync());
        Assert.False(refus.Headers.Contains("Quota-Reset"));
        Assert.Contains("Votre compte est suspendu", (await Lire(navigateur.GetAsync("/compte"))).Page);
    }

    [Fact]
    public async Task Seule_une_panne_du_service_rend_l_appel_au_mois_ou_il_a_ete_pris()
    {
        TestServer? courant = null;
        await using var serveur = await TestServer.StartAsync(app => app.MapGet("/v1/panne", IResult () =>
        {
            // Le mois change pendant le traitement
            courant!.Clock.Ahead += TimeSpan.FromDays(31);
            throw new InvalidOperationException("panne");
        }));
        courant = serveur;
        var client = serveur.ClientWith(await CreerCle(await Connecter(serveur, Awa)));

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/v1/countries/ZZ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/v1/bic/validate", new StringContent("{", Encoding.UTF8, "application/json"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/v1/countries?region=nulle")).StatusCode);
        Assert.Equal(3, serveur.Accounts.Calls(1));

        Assert.Equal(HttpStatusCode.InternalServerError, (await client.GetAsync("/v1/panne")).StatusCode);
        Assert.Equal(0, serveur.Accounts.Calls(1));
        serveur.Clock.Ahead = TimeSpan.Zero;
        Assert.Equal(3, serveur.Accounts.Calls(1));
    }

    [Fact]
    public async Task Une_cle_interne_n_a_ni_quota_ni_compteur()
    {
        await using var serveur = await TestServer.StartAsync();
        var client = serveur.ClientWith(serveur.Keys.Create("interne"));

        var reponse = await Appeler(client);

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.False(reponse.Headers.Contains("Quota-Limit"));
        Assert.Equal(0, Compter(serveur, "SELECT COUNT(*) FROM usage;"));
    }

    [Fact]
    public async Task Les_cles_d_un_compte_partagent_leur_debit()
    {
        await using var serveur = await TestServer.StartAsync();
        var navigateur = await Connecter(serveur, Awa);
        var clients = new[] { serveur.ClientWith(await CreerCle(navigateur)), serveur.ClientWith(await CreerCle(navigateur)) };

        var statuts = await Task.WhenAll(Enumerable.Range(0, 160).Select(async i => (await Appeler(clients[i % 2])).StatusCode));

        var acceptes = statuts.Count(statut => statut == HttpStatusCode.OK);
        Assert.InRange(acceptes, RequestGuard.Burst, RequestGuard.Burst + 3 * RequestGuard.PerSecond);
        // Un appel refusé par le débit n'est pas compté
        Assert.Equal(acceptes, serveur.Accounts.Calls(1));
    }

    [Fact]
    public async Task Personne_ne_touche_au_compte_d_un_autre()
    {
        await using var serveur = await TestServer.StartAsync();
        var awa = await Connecter(serveur, Awa);
        var bob = await Connecter(serveur, Bob);
        var cle = await CreerCle(awa, "Secret d'Awa");
        var interne = serveur.Keys.Create("interne");

        foreach (var id in new[] { 1, 2, 99 })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/compte/cles/{id}/revoquer")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await bob.PostAsync($"/compte/cles/{id}/revoquer", Formulaire(("x", "1")))).StatusCode);
            await serveur.Browser().PostAsync($"/compte/cles/{id}/revoquer", Formulaire(("x", "1")));
        }

        Assert.DoesNotContain("Secret d", (await Lire(bob.GetAsync("/compte"))).Page);
        Assert.Equal(HttpStatusCode.OK, (await Appeler(serveur.ClientWith(cle))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Appeler(serveur.ClientWith(interne))).StatusCode);

        Assert.Equal(HttpStatusCode.SeeOther, (await awa.PostAsync("/compte/cles/1/revoquer", Formulaire(("x", "1")))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Appeler(serveur.ClientWith(cle))).StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("https://kalyxo.cc")]
    [InlineData("https://api.kalyxo.cc.pirate.test")]
    public async Task Un_formulaire_venu_d_ailleurs_est_refuse_sans_rien_changer(string? origine)
    {
        await using var serveur = await TestServer.StartAsync();
        serveur.Accounts.Create(Awa);
        var jeton = serveur.Accounts.CreateLink(Awa)!;
        var ailleurs = serveur.Browser(origine);

        foreach (var route in new[] { "lien", "connexion", "cles", "cles/1/revoquer", "supprimer", "deconnexion" })
        {
            var (statut, page) = await Lire(ailleurs.PostAsync("/compte/" + route, Formulaire(("jeton", jeton), ("email", Awa))));
            Assert.Equal(HttpStatusCode.Forbidden, statut);
            Assert.Contains("Demande refusée", page);
        }

        Assert.Equal(Awa, serveur.Accounts.PeekLink(jeton));
        Assert.Empty(serveur.Mail.Sent);
        // L'API, elle, est appelée par des serveurs, sans origine
        Assert.Equal(HttpStatusCode.OK, (await Appeler(serveur.ClientWith(serveur.Keys.Create("interne")))).StatusCode);
    }

    [Fact]
    public async Task Renvoyer_le_formulaire_ne_cree_pas_une_seconde_cle_et_cinq_est_le_maximum()
    {
        await using var serveur = await TestServer.StartAsync();
        var navigateur = await Connecter(serveur, Awa);
        var formulaire = ("formulaire", AccountStore.NewToken());
        Assert.Equal(HttpStatusCode.OK, (await navigateur.PostAsync("/compte/cles", Formulaire(("nom", "a"), formulaire))).StatusCode);
        var (statut, page) = await Lire(navigateur.PostAsync("/compte/cles", Formulaire(("nom", "a"), formulaire)));
        Assert.Equal(HttpStatusCode.Conflict, statut);
        Assert.Contains("Elle ne peut plus être affichée", page);

        var resultats = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(() => serveur.Keys.CreateFor(1, "b", "f" + i, DateTimeOffset.UtcNow).Result)));
        Assert.Equal(4, resultats.Count(resultat => resultat == KeyCreation.Created));
        Assert.All(resultats.Where(resultat => resultat != KeyCreation.Created), resultat => Assert.Equal(KeyCreation.TooManyActive, resultat));
        Assert.Contains("cinq clés actives, le maximum", (await Lire(navigateur.GetAsync("/compte"))).Page);

        for (var i = 0; i < 15; i++)
        {
            Assert.True(serveur.Keys.Revoke(serveur.Keys.List(1).First(cle => cle.RevokedAt == null).Id, 1));
            Assert.Equal(KeyCreation.Created, serveur.Keys.CreateFor(1, "c", "g" + i, DateTimeOffset.UtcNow).Result);
        }

        serveur.Keys.Revoke(serveur.Keys.List(1).First(cle => cle.RevokedAt == null).Id, 1);
        Assert.Equal(KeyCreation.TooManyToday, serveur.Keys.CreateFor(1, "d", "h", DateTimeOffset.UtcNow).Result);
        Assert.Equal(KeyCreation.Created, serveur.Keys.CreateFor(1, "d", "h", DateTimeOffset.UtcNow.AddDays(1)).Result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a\nb")]
    [InlineData("123456789012345678901234567890123456789012345678901234567890123456789012345678901")]
    public async Task Un_nom_de_cle_vide_ou_trop_long_est_refuse(string nom)
    {
        await using var serveur = await TestServer.StartAsync();
        var navigateur = await Connecter(serveur, Awa);

        var (statut, page) = await Lire(navigateur.PostAsync("/compte/cles", Formulaire(("nom", nom), ("formulaire", AccountStore.NewToken()))));

        Assert.Equal(HttpStatusCode.BadRequest, statut);
        Assert.Contains("Donnez un nom à la clé", page);
        Assert.Matches("id=\"nom\"[^>]*aria-invalid=\"true\" aria-describedby=\"error\"", page);
        Assert.Empty(serveur.Keys.List(1));
    }

    [Fact]
    public async Task Un_compte_supprime_ne_laisse_ni_adresse_ni_cle_et_garde_son_compteur()
    {
        await using var serveur = await TestServer.StartAsync();
        var navigateur = await Connecter(serveur, Awa);
        var cle = await CreerCle(navigateur);
        await Appeler(serveur.ClientWith(cle));
        serveur.Accounts.CreateLink(Awa);

        var (faux, page) = await Lire(navigateur.PostAsync("/compte/supprimer", Formulaire(("email", Bob))));
        Assert.Equal(HttpStatusCode.BadRequest, faux);
        Assert.Contains("Rien n’a été supprimé", page);
        Assert.Contains("Votre compte est supprimé", (await Lire(navigateur.PostAsync("/compte/supprimer", Formulaire(("email", " AWA@exemple.com"))))).Page);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Appeler(serveur.ClientWith(cle))).StatusCode);
        Assert.Contains("Recevoir un lien", (await Lire(navigateur.GetAsync("/compte"))).Page);
        Assert.Empty(serveur.Keys.List());
        // Sans fermer la base ni vider son journal soi-même : c'est au service de le faire
        foreach (var fichier in Directory.GetFiles(serveur.Options.DataDirectory).Where(fichier => !fichier.EndsWith("-shm", StringComparison.Ordinal)))
        {
            await using var flux = new FileStream(fichier, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var lecteur = new StreamReader(flux, Encoding.Latin1);
            Assert.DoesNotContain(Awa, await lecteur.ReadToEndAsync());
        }

        // Recréer son compte ne remet pas le compteur à zéro, et le numéro n'est pas repris
        var nouveau = serveur.Accounts.Create(Awa)!;
        Assert.NotEqual(1, nouveau.Id);
        Assert.Equal(1, serveur.Accounts.Calls(nouveau.Id));
    }

    [Fact]
    public async Task Un_appel_pendant_la_suppression_rend_401_et_jamais_500()
    {
        await using var serveur = await TestServer.StartAsync();
        var client = serveur.ClientWith(await CreerCle(await Connecter(serveur, Awa)));

        var appels = Enumerable.Range(0, 30).Select(_ => Appeler(client)).ToList();
        serveur.Accounts.Delete(1);

        Assert.All(await Task.WhenAll(appels), reponse => Assert.Contains(reponse.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Unauthorized }));
        Assert.False(new AccountStore(new Database(serveur.Options.DataDirectory), TimeProvider.System).Take(1, "2026-12").AccountExists);
    }

    [Fact]
    public async Task Une_copie_restauree_ne_ressuscite_pas_un_compte_supprime()
    {
        await using var serveur = await TestServer.StartAsync();
        serveur.Accounts.Create(Awa);
        serveur.Accounts.Create(Bob);
        var copie = Directory.CreateTempSubdirectory("tessera-copie-").FullName;
        using (var connexion = new Database(serveur.Options.DataDirectory).Open())
        using (var commande = connexion.CreateCommand())
        {
            commande.CommandText = $"VACUUM INTO '{Path.Combine(copie, "comptes.db")}';";
            await commande.ExecuteNonQueryAsync();
        }

        serveur.Accounts.Delete(1);
        foreach (var fichier in Directory.GetFiles(serveur.Options.DataDirectory).Where(fichier => !Path.GetFileName(fichier).StartsWith("comptes.db", StringComparison.Ordinal)))
            File.Copy(fichier, Path.Combine(copie, Path.GetFileName(fichier)));

        await using var restaure = await TestServer.StartAsync(restoreFrom: copie);
        Assert.Equal(Bob, restaure.Accounts.List().Single().Account.Email);
        Directory.Delete(copie, true);
    }

    [Fact]
    public async Task Une_base_du_programme_precedent_garde_ses_cles_et_reste_lisible_par_lui()
    {
        var dossier = Directory.CreateTempSubdirectory("tessera-v1-").FullName;
        const string Cle = "tsk_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
        using (var connexion = new SqliteConnection($"Data Source={Path.Combine(dossier, "comptes.db")};Pooling=False"))
        {
            await connexion.OpenAsync();
            using var commande = connexion.CreateCommand();
            commande.CommandText = """
                CREATE TABLE api_keys (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL, prefix TEXT NOT NULL, hash BLOB NOT NULL UNIQUE, created_at TEXT NOT NULL, revoked_at TEXT);
                INSERT INTO api_keys (name, prefix, hash, created_at) VALUES ('ancienne', 'tsk_AAAAAAAA', $hash, '2026-12-25T00:00:00Z');
                PRAGMA user_version = 1;
                """;
            commande.Parameters.AddWithValue("$hash", System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(Cle)));
            await commande.ExecuteNonQueryAsync();
        }

        await using var serveur = await TestServer.StartAsync(restoreFrom: dossier);
        var reponse = await Appeler(serveur.ClientWith(Cle));
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.False(reponse.Headers.Contains("Quota-Limit"));
        // Les écritures de l'ancien programme passent encore
        Assert.Equal(0, Compter(serveur, "INSERT INTO api_keys (name, prefix, hash, created_at) VALUES ('a', 'b', x'00', 'c'); SELECT COUNT(*) FROM api_keys WHERE hash = x'00' AND account_id IS NOT NULL;"));
        Directory.Delete(dossier, true);
    }

    [Fact]
    public async Task Les_journaux_ne_contiennent_ni_adresse_ni_jeton_ni_session()
    {
        await using var serveur = await TestServer.StartAsync();
        var navigateur = serveur.Browser();
        await navigateur.PostAsync("/compte/lien", Formulaire(("email", Awa)));
        var jeton = Jeton((await serveur.Mail.Wait()).Text);
        await navigateur.GetAsync("/compte/connexion?jeton=" + jeton);
        var connexion = await navigateur.PostAsync("/compte/connexion", Formulaire(("jeton", jeton)));
        var session = Regex.Match(connexion.Headers.GetValues("Set-Cookie").First(), "=([^;]+)").Groups[1].Value;
        await navigateur.GetAsync("/compte/" + Awa);
        await navigateur.PostAsync("/compte/supprimer", Formulaire(("email", Awa)));

        Assert.Contains("Lien de connexion envoyé", serveur.Logs);
        Assert.Matches("GET /compte/connexion 200", serveur.Logs);
        Assert.DoesNotContain("exemple", serveur.Logs);
        Assert.DoesNotContain(jeton, serveur.Logs);
        Assert.DoesNotContain(session, serveur.Logs);
    }

    [Theory]
    [InlineData("fr", "Se connecter", "Cette page n’existe pas", "Vos données")]
    [InlineData("en", "Sign in", "This page does not exist", "Your data")]
    public async Task Les_pages_sont_dans_la_langue_demandee_sans_script_ni_mise_en_cache(string langue, string connexion, string absente, string donnees)
    {
        await using var serveur = await TestServer.StartAsync();
        var navigateur = await Connecter(serveur, Awa);

        foreach (var (route, statut, texte) in new[]
        {
            ("", 200, langue == "fr" ? "Mon compte" : "My account"), ("/donnees", 200, donnees), ("/nulle-part", 404, absente),
            ("/connexion?jeton=x&", 410, langue == "fr" ? "Ce lien ne marche plus" : "This link no longer works"), ("/supprimer", 200, langue == "fr" ? "Supprimer votre compte" : "Delete your account"),
        })
        {
            var reponse = await navigateur.GetAsync($"/compte{route}{(route.EndsWith('&') ? "" : "?")}lang={langue}");
            var page = await reponse.Content.ReadAsStringAsync();
            Assert.Equal(statut, (int)reponse.StatusCode);
            Assert.Contains(texte, page);
            Assert.Contains($"<html lang=\"{langue}\">", page);
            Assert.DoesNotMatch("<script| style=| onclick=", page);
            Assert.Contains("no-store", reponse.Headers.CacheControl!.ToString());
            Assert.Contains("form-action 'self'", reponse.Headers.GetValues("Content-Security-Policy").Single());
            Assert.Equal("same-origin", reponse.Headers.GetValues("Referrer-Policy").Single());
            Assert.All(Regex.Matches(page, "(?:action|href)=\"(/compte[^\"]*)\"").Select(lien => lien.Groups[1].Value), lien => Assert.Contains("?lang=", lien));
        }

        Assert.Contains(connexion, (await Lire(serveur.Browser().GetAsync("/compte?lang=" + langue))).Page);
    }

    [Fact]
    public async Task Un_formulaire_demesure_ou_d_un_autre_type_recoit_une_page()
    {
        await using var serveur = await TestServer.StartAsync();

        var (grand, page) = await Lire(serveur.Browser().PostAsync("/compte/lien", Formulaire(("email", new string('a', 5000)))));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, grand);
        Assert.StartsWith("<!doctype html>", page);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await serveur.Browser().PostAsync("/compte/lien", new StringContent("{}", Encoding.UTF8, "application/json"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await serveur.Browser().PostAsync("/compte/lien", Formulaire(("email", "awa@exemple")))).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await serveur.Browser().PostAsync("/compte/lien", new MultipartFormDataContent())).StatusCode);
        var milleChamps = new StringContent(string.Join('&', Enumerable.Repeat("a", 1500)), Encoding.UTF8, "application/x-www-form-urlencoded");
        Assert.Equal(HttpStatusCode.BadRequest, (await serveur.Browser().PostAsync("/compte/lien", milleChamps)).StatusCode);
        Assert.DoesNotContain("imprévue", serveur.Logs);
    }

    [Fact]
    public async Task Les_commandes_gerent_les_comptes()
    {
        await using var serveur = await TestServer.StartAsync();
        (int Code, string Texte) Commande(params string[] args)
        {
            var sortie = new StringWriter();
            return (KeyCommands.Run(["accounts", .. args], serveur.Options, false, sortie, sortie), sortie.ToString());
        }

        (int Code, string Texte) Creer(string adresse)
        {
            var sortie = new StringWriter();
            return (KeyCommands.Run(["accounts", "create"], serveur.Options, false, sortie, sortie, new StringReader(adresse + "\n")), sortie.ToString());
        }

        Assert.EndsWith("Compte 1 créé, 1000 appels par mois.", Creer("Awa@exemple.com").Texte.Trim());
        Assert.Equal(2, Creer(Awa).Code);
        Assert.Equal(2, Creer("awa").Code);
        Assert.Equal(2, Commande("create", Bob).Code);          // une adresse en argument irait dans le journal de sudo
        Assert.Equal(0, Commande("set-limit", "1", "50").Code);
        Assert.Contains(Awa + "\t0 / 50", Commande("list").Texte);
        var lien = Commande("link", "1").Texte;
        Assert.StartsWith("https://api.kalyxo.cc/compte/connexion?jeton=", lien);
        var session = serveur.Accounts.UseLink(Jeton(lien), false);
        Assert.NotNull(session);
        Assert.Equal(0, Commande("end-sessions").Code);
        Assert.Null(serveur.Accounts.FindBySession(session));
        Assert.Equal(0, Commande("delete", "1").Code);
        foreach (var args in new[] { new[] { "delete", "1" }, ["set-limit", "1", "5"], ["link", "1"], ["set-limit", "1", "-5"], [], ["autre"] })
            Assert.Equal(2, Commande(args).Code);
    }

    [Fact]
    public void Les_reglages_ne_montrent_pas_la_cle_d_envoi()
    {
        Environment.SetEnvironmentVariable("RESEND_API_KEY", "re_secret_de_test");
        try
        {
            Assert.DoesNotContain("re_secret", TesseraOptions.FromEnvironment().ToString());
        }
        finally
        {
            Environment.SetEnvironmentVariable("RESEND_API_KEY", null);
        }
    }

    [Fact]
    public async Task Une_suppression_qui_echoue_ne_supprime_rien_plus_tard()
    {
        await using var serveur = await TestServer.StartAsync();
        serveur.Accounts.Create(Awa);
        using (var connexion = new Database(serveur.Options.DataDirectory).Open())
        using (var commande = connexion.CreateCommand())
        {
            commande.CommandText = "CREATE TRIGGER refus BEFORE DELETE ON accounts BEGIN SELECT RAISE(ABORT, 'essai'); END;";
            await commande.ExecuteNonQueryAsync();
        }

        Assert.Throws<SqliteException>(() => serveur.Accounts.Delete(1));

        Assert.Equal(0, serveur.Accounts.ReplayDeletions());
        Assert.NotNull(serveur.Accounts.Find(Awa));
    }

    [Fact]
    public async Task Resend_en_echec_ne_met_ni_adresse_ni_message_dans_les_journaux_et_une_coupure_se_reessaie()
    {
        var recus = 0;
        await using var resend = WebApplication.CreateSlimBuilder().Build();
        resend.Urls.Add("http://127.0.0.1:0");
        resend.MapPost("/", (HttpContext context) =>
        {
            Assert.Equal("Bearer re_essai", context.Request.Headers.Authorization);
            recus++;
            if (recus == 1)
                context.Abort();          // coupure, puis panne, puis refus de l'adresse
            return Results.Text($"{{\"message\":\"invalid {Awa}\"}}", statusCode: recus == 2 ? 500 : 422);
        });
        await resend.StartAsync();
        await using var serveur = await TestServer.StartAsync(options: options => options with { MailUrl = resend.Urls.Single() + "/", MailKey = "re_essai" }, realMail: true);

        await serveur.Browser().PostAsync("/compte/lien", Formulaire(("email", Awa)));
        for (var i = 0; i < 600 && !serveur.Logs.Contains("non envoyé"); i++)
            await Task.Delay(25);

        Assert.Contains("Lien de connexion non envoyé : 422", serveur.Logs);
        Assert.Equal(3, recus);
        Assert.DoesNotContain("exemple", serveur.Logs);
        Assert.DoesNotContain("re_essai", serveur.Logs);
    }
}
