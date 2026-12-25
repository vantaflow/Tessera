using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kalyxo.Tessera.Core.Utilities;
using PhoneNumbers;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace Kalyxo.Tessera.Web.Tests;

/// <summary>Chaque route, appelée par HTTP avec une vraie clé.</summary>
public sealed class EndpointTests : IAsyncLifetime
{
    private TestServer _serveur = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _serveur = await TestServer.StartAsync();
        _client = _serveur.ClientWith(_serveur.Keys.Create("tests"));
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _serveur.DisposeAsync();
    }

    private async Task<(HttpStatusCode Statut, JsonNode Corps)> Envoyer(string route, string json)
    {
        // Une clé par appel : ces tests ne portent pas sur la limite de débit.
        using var client = _serveur.ClientWith(_serveur.Keys.Create("appel"));
        var reponse = await client.PostAsync("/v1/" + route, new StringContent(json, Encoding.UTF8, "application/json"));
        return (reponse.StatusCode, JsonNode.Parse(await reponse.Content.ReadAsStringAsync())!);
    }

    private async Task Attendre(string route, string json, string attendu)
    {
        var (statut, corps) = await Envoyer(route, json);

        Assert.True(statut == HttpStatusCode.OK, $"{statut} {corps.ToJsonString()}");
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(attendu), corps), corps.ToJsonString());
    }

    private async Task Refuser(string route, string json, string champ)
    {
        var (statut, corps) = await Envoyer(route, json);

        Assert.Equal(HttpStatusCode.BadRequest, statut);
        Assert.Equal("invalid_request", (string?)corps["code"]);
        Assert.True(corps["errors"]?[champ] != null, corps.ToJsonString());
    }

    [Theory]
    [InlineData("iban/validate", "{\"iban\":\"fr14 2004 1010 0505 0001 3m02 606\"}",
        "{\"valid\":true,\"reason\":null,\"countryCode\":\"FR\",\"inRegistry\":true,\"formatted\":\"FR14 2004 1010 0505 0001 3M02 606\"}")]
    [InlineData("iban/validate", "{\"iban\":\"MA64011519000001205000534921\"}",
        "{\"valid\":true,\"reason\":null,\"countryCode\":\"MA\",\"inRegistry\":false,\"formatted\":\"MA64 0115 1900 0001 2050 0053 4921\"}")]
    [InlineData("iban/validate", "{\"iban\":\"FR1520041010050500013M02606\"}",
        "{\"valid\":false,\"reason\":\"checksum\",\"countryCode\":null,\"inRegistry\":null,\"formatted\":null}")]
    [InlineData("iban/validate", "{\"iban\":\"\"}",
        "{\"valid\":false,\"reason\":\"format\",\"countryCode\":null,\"inRegistry\":null,\"formatted\":null}")]
    [InlineData("bic/validate", "{\"bic\":\"BCMAMAMC\"}", "{\"valid\":true,\"reason\":null,\"countryCode\":\"MA\"}")]
    [InlineData("bic/validate", "{\"bic\":\"DEUTZZFF\"}", "{\"valid\":false,\"reason\":\"country\",\"countryCode\":null}")]
    [InlineData("vat/validate", "{\"vatNumber\":\"FR40303265045\"}", "{\"valid\":true,\"reason\":null,\"countryCode\":\"FR\",\"checkDigitVerified\":true}")]
    [InlineData("vat/validate", "{\"vatNumber\":\"40303265045\",\"countryCode\":\"FR\"}", "{\"valid\":true,\"reason\":null,\"countryCode\":\"FR\",\"checkDigitVerified\":true}")]
    [InlineData("vat/validate", "{\"vatNumber\":\"FR41303265045\"}", "{\"valid\":false,\"reason\":\"invalid\",\"countryCode\":\"FR\",\"checkDigitVerified\":false}")]
    [InlineData("vat/validate", "{\"vatNumber\":\"FR0J303265045\"}", "{\"valid\":true,\"reason\":null,\"countryCode\":\"FR\",\"checkDigitVerified\":false}")]
    [InlineData("vat/validate", "{\"vatNumber\":\"EE123456789\"}", "{\"valid\":true,\"reason\":null,\"countryCode\":\"EE\",\"checkDigitVerified\":false}")]
    [InlineData("vat/validate", "{\"vatNumber\":\"GBGD001\"}", "{\"valid\":true,\"reason\":null,\"countryCode\":\"GB\",\"checkDigitVerified\":false}")]
    [InlineData("vat/validate", "{\"vatNumber\":\"IE1A23456B\"}", "{\"valid\":true,\"reason\":null,\"countryCode\":\"IE\",\"checkDigitVerified\":false}")]
    [InlineData("vat/validate", "{\"vatNumber\":\"ESK1234567L\"}", "{\"valid\":true,\"reason\":null,\"countryCode\":\"ES\",\"checkDigitVerified\":false}")]
    [InlineData("vat/validate", "{\"vatNumber\":\"FR40303265045\",\"countryCode\":\"US\"}", "{\"valid\":false,\"reason\":\"country\",\"countryCode\":null,\"checkDigitVerified\":false}")]
    [InlineData("vat/validate", "{\"vatNumber\":\"\",\"countryCode\":\"FR\"}", "{\"valid\":false,\"reason\":\"invalid\",\"countryCode\":\"FR\",\"checkDigitVerified\":false}")]
    [InlineData("vat/validate", "{\"vatNumber\":\"US123456789\"}", "{\"valid\":false,\"reason\":\"country\",\"countryCode\":null,\"checkDigitVerified\":false}")]
    [InlineData("phone/parse", "{\"number\":\"77 123 45 67\",\"countryCode\":\"SN\"}",
        "{\"valid\":true,\"reason\":null,\"countryCode\":\"SN\",\"e164\":\"+221771234567\",\"national\":\"77 123 45 67\",\"international\":\"+221 77 123 45 67\",\"type\":\"mobile\"}")]
    [InlineData("phone/parse", "{\"number\":\"+2250701020304\"}",
        "{\"valid\":true,\"reason\":null,\"countryCode\":\"CI\",\"e164\":\"+2250701020304\",\"national\":\"07 01 02 0304\",\"international\":\"+225 07 01 02 0304\",\"type\":\"mobile\"}")]
    public Task Une_valeur_est_validee(string route, string demande, string attendu) => Attendre(route, demande, attendu);

    [Theory]
    [InlineData("0771234567", "SN", "length")]        // pas de 0 national au Sénégal
    [InlineData("121234567", "SN", "invalid")]
    [InlineData("771234567", null, "country")]
    [InlineData("77123", "SN", "length")]
    [InlineData("+999123456789", null, "country")]
    [InlineData("0800 FLEURS", "FR", "format")]
    [InlineData("0612345678 poste 12", "FR", "format")]
    [InlineData("", "FR", "format")]
    public async Task Un_telephone_faux_rend_un_motif_et_aucune_forme(string numero, string? pays, string motif)
    {
        var (statut, corps) = await Envoyer("phone/parse", JsonSerializer.Serialize(new { number = numero, countryCode = pays }));

        Assert.Equal(HttpStatusCode.OK, statut);
        Assert.False((bool)corps["valid"]!);
        Assert.Equal(motif, (string?)corps["reason"]);
        Assert.Null(corps["e164"]);
        Assert.Null(corps["national"]);
        Assert.Null(corps["international"]);
    }

    [Fact]
    public async Task Le_numero_d_exemple_de_chaque_pays_garde_tous_ses_chiffres()
    {
        var bibliotheque = PhoneNumberUtil.GetInstance();
        var pays = bibliotheque.GetSupportedRegions().OrderBy(code => code, StringComparer.Ordinal).ToList();
        Assert.True(pays.Count > 240);

        async Task<string?> Controler(string code)
        {
            var e164 = bibliotheque.Format(bibliotheque.GetExampleNumber(code), PhoneNumberFormat.E164);
            var (_, corps) = await Envoyer("phone/parse", JsonSerializer.Serialize(new { number = e164 }));
            var chiffres = string.Concat(((string?)corps["international"] ?? "").Where(char.IsAsciiDigit));
            if ((string?)corps["e164"] != e164 || "+" + chiffres != e164)
                return code;

            // La forme nationale, renvoyée avec son pays, redonne le même numéro : aucun chiffre n'est perdu
            var (_, retour) = await Envoyer("phone/parse", JsonSerializer.Serialize(new { number = (string?)corps["national"], countryCode = code }));
            return (string?)retour["e164"] == e164 ? null : code + " " + corps["national"];
        }

        // Par paquets : le service n'accepte que 200 connexions à la fois
        var ecarts = new List<string?>();
        foreach (var paquet in pays.Chunk(50))
            ecarts.AddRange(await Task.WhenAll(paquet.Select(Controler)));

        Assert.Empty(ecarts.Where(code => code != null));
    }

    private const string Qr = "{\"merchantName\":\"Café Élégant\",\"merchantCity\":\"Thiès\",\"countryCode\":\"SN\",\"currency\":\"XOF\"," +
        "\"merchantAccount\":{\"guid\":\"sn.exemple\",\"id\":\"M-001\"}";

    [Fact]
    public async Task Un_QR_cree_se_relit_avec_le_meme_montant_et_son_image_porte_le_meme_texte()
    {
        var (statut, cree) = await Envoyer("emv-qr", Qr + ",\"amount\":\"1000\",\"image\":true}");
        Assert.Equal(HttpStatusCode.OK, statut);
        var texte = (string)cree["payload"]!;

        Assert.Contains("54041000", texte);
        Assert.Equal(("Cafe Elegant", "Thies", "1000", "dynamic"),
            ((string?)cree["merchantName"], (string?)cree["merchantCity"], (string?)cree["amount"], (string?)cree["mode"]));
        Assert.Equal(texte, LireImage(Convert.FromBase64String((string)cree["png"]!)));
        await Attendre("emv-qr/parse", JsonSerializer.Serialize(new { payload = texte }),
            "{\"valid\":true,\"reason\":null,\"merchantName\":\"Cafe Elegant\",\"merchantCity\":\"Thies\",\"countryCode\":\"SN\",\"currency\":\"XOF\"," +
            "\"amount\":\"1000\",\"merchantAccount\":{\"guid\":\"sn.exemple\",\"id\":\"M-001\"},\"categoryCode\":\"0000\",\"mode\":\"dynamic\",\"tip\":null,\"additionalData\":null}");
    }

    [Fact]
    public async Task Sans_montant_le_payeur_choisit_et_le_QR_est_reutilisable()
    {
        var (_, corps) = await Envoyer("emv-qr", Qr + "}");

        Assert.Null(corps["amount"]);
        Assert.Null(corps["png"]);
        Assert.Equal("static", (string?)corps["mode"]);
        Assert.Equal("dynamic", (string?)(await Envoyer("emv-qr", Qr + ",\"mode\":\"dynamic\"}")).Corps["mode"]);
        Assert.Equal("static", (string?)(await Envoyer("emv-qr", Qr + ",\"mode\":\"static\",\"amount\":\"5\"}")).Corps["mode"]);
    }

    [Theory]
    [InlineData("}", "amount\":\"10.5", "amount")]
    [InlineData("}", "amount\":\"0", "amount")]
    [InlineData("}", "amount\":\"-5", "amount")]
    [InlineData("}", "amount\":\"1e3", "amount")]
    [InlineData("}", "amount\":\"1 000", "amount")]
    [InlineData("}", "amount\":\"1,5", "amount")]
    [InlineData("}", "amount\":\"99999999999999", "amount")]
    [InlineData("}", "categoryCode\":\"59", "categoryCode")]
    [InlineData("}", "mode\":\"11", "mode")]
    [InlineData("\"XOF\"", "\"xof\"", "currency")]
    [InlineData("\"XOF\"", "\"952\"", "currency")]
    [InlineData("\"SN\"", "\"sn\"", "countryCode")]
    [InlineData("\"Thiès\"", "\"Saint-Louis du Sénégal\"", "merchantCity")]
    [InlineData("\"Café Élégant\"", "\"متجر\"", "merchantName")]
    [InlineData("\"M-001\"", "\" \"", "merchantAccount.id")]
    [InlineData("\"sn.exemple\"", "\"\"", "merchantAccount.guid")]
    public Task Un_QR_impossible_est_refuse_en_nommant_le_champ(string cherche, string remplace, string champ)
    {
        var demande = cherche == "}" ? Qr + ",\"" + remplace + "\"}" : (Qr + "}").Replace(cherche, remplace);
        return Refuser("emv-qr", demande, champ);
    }

    [Fact]
    public async Task Un_montant_en_nombre_JSON_ou_un_QR_sans_beneficiaire_est_refuse()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Envoyer("emv-qr", Qr + ",\"amount\":1000}")).Statut);
        Assert.Equal(HttpStatusCode.BadRequest, (await Envoyer("emv-qr", "{\"merchantName\":\"A\",\"merchantCity\":\"B\",\"countryCode\":\"SN\",\"currency\":\"XOF\"}")).Statut);
        Assert.Equal(HttpStatusCode.BadRequest, (await Envoyer("amounts/vat", "{\"amount\":1000,\"rate\":\"20\",\"decimals\":2}")).Statut);
        Assert.Equal(HttpStatusCode.BadRequest, (await Envoyer("amounts/round", "{\"amount\":\"1\",\"decimals\":\"2\"}")).Statut);
    }

    [Fact]
    public async Task Un_QR_faux_ou_avec_frais_est_signale()
    {
        await Verifier("bonjour", "format");
        await Verifier("00020101021129", "truncated");
        var debut = "00020101021229080004ABCD52045999530395254041000550202560250" + "5802SN5908Boutique6005Dakar6304";
        await Verifier(debut + "0000", "checksum");
        var (_, frais) = await Envoyer("emv-qr/parse", JsonSerializer.Serialize(new { payload = debut + EmvQrCode.Checksum(debut) }));
        Assert.Equal(("1000", "fixed", "50"), ((string?)frais["amount"], (string?)frais["tip"]!["kind"], (string?)frais["tip"]!["value"]));

        async Task Verifier(string texte, string motif)
        {
            var (statut, corps) = await Envoyer("emv-qr/parse", JsonSerializer.Serialize(new { payload = texte }));
            Assert.Equal(HttpStatusCode.OK, statut);
            Assert.Equal((false, motif), ((bool)corps["valid"]!, (string?)corps["reason"]));
        }
    }

    [Theory]
    [InlineData("amounts/round", "{\"amount\":\"2.345\",\"decimals\":2}", "{\"amount\":\"2.35\"}")]
    [InlineData("amounts/round", "{\"amount\":\"-2.345\",\"decimals\":2}", "{\"amount\":\"-2.35\"}")]
    [InlineData("amounts/round", "{\"amount\":\"2.5\",\"decimals\":0}", "{\"amount\":\"3\"}")]
    [InlineData("amounts/round", "{\"amount\":\"2.5\",\"decimals\":2}", "{\"amount\":\"2.50\"}")]
    [InlineData("amounts/round", "{\"amount\":\"0.5\",\"decimals\":4}", "{\"amount\":\"0.5000\"}")]
    [InlineData("amounts/round", "{\"amount\":\"-0\",\"decimals\":2}", "{\"amount\":\"0.00\"}")]
    [InlineData("amounts/round", "{\"amount\":\"-0.001\",\"decimals\":2}", "{\"amount\":\"0.00\"}")]
    [InlineData("amounts/vat", "{\"amount\":\"1000.00\",\"rate\":\"20\",\"decimals\":0}", "{\"net\":\"1000\",\"vat\":\"200\",\"gross\":\"1200\"}")]
    [InlineData("amounts/vat", "{\"amount\":\"10\",\"rate\":\"20\",\"decimals\":2}", "{\"net\":\"10.00\",\"vat\":\"2.00\",\"gross\":\"12.00\"}")]
    [InlineData("amounts/vat", "{\"amount\":\"1000\",\"rate\":\"19.25\",\"decimals\":0}", "{\"net\":\"1000\",\"vat\":\"193\",\"gross\":\"1193\"}")]
    [InlineData("amounts/vat", "{\"amount\":\"1193\",\"rate\":\"19.25\",\"decimals\":0,\"amountIncludesVat\":true}", "{\"net\":\"1000\",\"vat\":\"193\",\"gross\":\"1193\"}")]
    [InlineData("business-days/add", "{\"date\":\"2026-12-25\",\"days\":1}", "{\"date\":\"2026-12-28\"}")]
    [InlineData("business-days/add", "{\"date\":\"2026-12-28\",\"days\":-1}", "{\"date\":\"2026-12-25\"}")]
    [InlineData("business-days/add", "{\"date\":\"2026-12-26\",\"days\":0}", "{\"date\":\"2026-12-26\"}")]
    [InlineData("business-days/add", "{\"date\":\"2026-12-24\",\"days\":1,\"restDays\":[\"friday\",\"saturday\"],\"holidays\":[\"2026-12-27\"]}", "{\"date\":\"2026-12-28\"}")]
    [InlineData("business-days/count", "{\"start\":\"2026-12-21\",\"end\":\"2026-12-28\"}", "{\"days\":5}")]
    [InlineData("business-days/count", "{\"start\":\"2026-12-28\",\"end\":\"2026-12-21\"}", "{\"days\":-5}")]
    [InlineData("business-days/count", "{\"start\":\"2026-12-21\",\"end\":\"2026-12-28\",\"holidays\":[\"2026-12-25\",\"2026-12-26\"]}", "{\"days\":4}")]
    [InlineData("business-days/count", "{\"start\":\"2026-12-21\",\"end\":\"2026-12-28\",\"restDays\":[]}", "{\"days\":7}")]
    [InlineData("time/convert", "{\"dateTime\":\"2026-12-25T14:30:00\",\"from\":\"Europe/Paris\",\"to\":\"Africa/Dakar\"}",
        "{\"dateTime\":\"2026-12-25T13:30:00\",\"offset\":\"+00:00\",\"utc\":\"2026-12-25T13:30:00Z\",\"ambiguous\":false}")]
    [InlineData("time/convert", "{\"dateTime\":\"2026-10-25T02:30:00\",\"from\":\"Europe/Paris\",\"to\":\"Asia/Kolkata\"}",
        "{\"dateTime\":\"2026-10-25T06:00:00\",\"offset\":\"+05:30\",\"utc\":\"2026-10-25T00:30:00Z\",\"ambiguous\":true}")]
    public Task Un_calcul_rend_la_valeur_exacte(string route, string demande, string attendu) => Attendre(route, demande, attendu);

    [Theory]
    [InlineData("iban/validate", "{\"iban\":\"$65\"}", "iban")]
    [InlineData("vat/validate", "{\"vatNumber\":\"1\",\"countryCode\":\"fr\"}", "countryCode")]
    [InlineData("phone/parse", "{\"number\":\"1\",\"countryCode\":\"FRA\"}", "countryCode")]
    [InlineData("amounts/round", "{\"amount\":\"1\",\"decimals\":5}", "decimals")]
    [InlineData("amounts/round", "{\"amount\":\"\",\"decimals\":2}", "amount")]
    [InlineData("amounts/round", "{\"amount\":\"-\",\"decimals\":2}", "amount")]
    [InlineData("amounts/round", "{\"amount\":\".\",\"decimals\":2}", "amount")]
    [InlineData("amounts/round", "{\"amount\":\"5.\",\"decimals\":2}", "amount")]
    [InlineData("amounts/round", "{\"amount\":\"+5\",\"decimals\":2}", "amount")]
    [InlineData("amounts/round", "{\"amount\":\".5\",\"decimals\":2}", "amount")]
    [InlineData("amounts/round", "{\"amount\":\"1.2.3\",\"decimals\":2}", "amount")]
    [InlineData("amounts/round", "{\"amount\":\"1000000000000000\",\"decimals\":2}", "amount")]
    [InlineData("amounts/round", "{\"amount\":\"--1\",\"decimals\":2}", "amount")]
    [InlineData("amounts/round", "{\"amount\":\"99999999999999999999999999999999\",\"decimals\":2}", "amount")]
    [InlineData("amounts/round", "{\"amount\":\"0.123456789012345678901234567891\",\"decimals\":2}", "amount")]
    [InlineData("amounts/vat", "{\"amount\":\"1.005\",\"rate\":\"20\",\"decimals\":2}", "amount")]
    [InlineData("amounts/vat", "{\"amount\":\"1000000000000000\",\"rate\":\"20\",\"decimals\":2}", "amount")]
    [InlineData("amounts/vat", "{\"amount\":\"1\",\"rate\":\"101\",\"decimals\":2}", "rate")]
    [InlineData("amounts/vat", "{\"amount\":\"1\",\"rate\":\"20\",\"decimals\":-1}", "decimals")]
    [InlineData("business-days/add", "{\"date\":\"2026-02-30\",\"days\":1}", "date")]
    [InlineData("business-days/add", "{\"date\":\"1899-12-31\",\"days\":1}", "date")]
    [InlineData("business-days/add", "{\"date\":\"2026-12-25\",\"days\":10001}", "days")]
    [InlineData("business-days/add", "{\"date\":\"2026-12-25\",\"days\":-2147483648}", "days")]
    [InlineData("business-days/add", "{\"date\":\"2200-12-31\",\"days\":1}", "days")]
    [InlineData("business-days/add", "{\"date\":\"2026-12-25\",\"days\":1,\"restDays\":[\"Friday\"]}", "restDays")]
    [InlineData("business-days/add", "{\"date\":\"2026-12-25\",\"days\":1,\"restDays\":[\"monday\",\"tuesday\",\"wednesday\",\"thursday\",\"friday\",\"saturday\",\"sunday\"]}", "restDays")]
    [InlineData("business-days/add", "{\"date\":\"2026-12-25\",\"days\":1,\"holidays\":[\"25/12/2026\"]}", "holidays")]
    [InlineData("business-days/count", "{\"start\":\"2026-12-25\",\"end\":\"2201-01-01\"}", "end")]
    [InlineData("time/convert", "{\"dateTime\":\"2026-03-29T02:30:00\",\"from\":\"Europe/Paris\",\"to\":\"UTC\"}", "dateTime")]
    [InlineData("time/convert", "{\"dateTime\":\"1850-06-01T12:00:00\",\"from\":\"UTC\",\"to\":\"UTC\"}", "dateTime")]
    [InlineData("time/convert", "{\"dateTime\":\"2201-01-01T12:00:00\",\"from\":\"UTC\",\"to\":\"UTC\"}", "dateTime")]
    [InlineData("time/convert", "{\"dateTime\":\"2026-03-29 12:30\",\"from\":\"Europe/Paris\",\"to\":\"UTC\"}", "dateTime")]
    [InlineData("time/convert", "{\"dateTime\":\"2026-12-25T14:30:00\",\"from\":\"../../etc/passwd\",\"to\":\"UTC\"}", "from")]
    [InlineData("time/convert", "{\"dateTime\":\"2026-12-25T14:30:00\",\"from\":\"UTC\",\"to\":\"Romance Standard Time\"}", "to")]
    [InlineData("time/convert", "{\"dateTime\":\"2026-12-25T14:30:00\",\"from\":\"UTC\",\"to\":\"Lune/Mer\"}", "to")]
    public Task Une_valeur_hors_contrat_rend_400_en_nommant_le_champ(string route, string demande, string champ)
    {
        return Refuser(route, demande.Replace("$65", new string('1', 65)), champ);
    }

    [Fact]
    public async Task Un_element_null_dans_une_liste_ou_367_feries_rendent_400()
    {
        var feries = string.Join(',', Enumerable.Repeat("\"2026-12-25\"", 367));

        await Refuser("business-days/add", "{\"date\":\"2026-12-25\",\"days\":1,\"holidays\":[" + feries + "]}", "holidays");
        await Refuser("business-days/add", "{\"date\":\"2026-12-25\",\"days\":1,\"holidays\":[null]}", "holidays");
        await Refuser("business-days/add", "{\"date\":\"2026-12-25\",\"days\":1,\"restDays\":[null]}", "restDays");
    }

    [Fact]
    public async Task Les_pays_et_les_devises_se_lisent_par_code()
    {
        async Task<(HttpStatusCode, JsonNode)> Lire(string route)
        {
            var reponse = await _client.GetAsync("/v1/" + route);
            return (reponse.StatusCode, JsonNode.Parse(await reponse.Content.ReadAsStringAsync())!);
        }

        const string senegal = "{\"iso2\":\"SN\",\"iso3\":\"SEN\",\"name\":\"Sénégal\",\"phoneCode\":\"221\",\"currency\":\"XOF\",\"capital\":\"Dakar\",\"region\":\"UEMOA\"}";
        var (statut, parIso2) = await Lire("countries/SN");
        Assert.Equal(HttpStatusCode.OK, statut);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(senegal), parIso2), parIso2.ToJsonString());
        Assert.True(JsonNode.DeepEquals(parIso2, (await Lire("countries/SEN")).Item2));
        Assert.Equal(HttpStatusCode.NotFound, (await Lire("countries/ZZ")).Item1);

        Assert.Equal(213, (await Lire("countries")).Item2["countries"]!.AsArray().Count);
        Assert.Equal(8, (await Lire("countries?region=UEMOA")).Item2["countries"]!.AsArray().Count);
        Assert.Equal(HttpStatusCode.BadRequest, (await Lire("countries?region=Afrique")).Item1);
        Assert.Equal(HttpStatusCode.BadRequest, (await Lire("countries?region=")).Item1);

        var (_, tnd) = await Lire("currencies/TND/countries");
        Assert.Equal((3, "TN"), ((int)tnd["decimals"]!, (string?)tnd["countries"]![0]!["iso2"]));
        Assert.Equal(8, (await Lire("currencies/XOF/countries")).Item2["countries"]!.AsArray().Count);
        Assert.Equal(HttpStatusCode.NotFound, (await Lire("currencies/952/countries")).Item1);
        Assert.Equal(HttpStatusCode.NotFound, (await Lire("currencies/ZZZ/countries")).Item1);
    }

    [Fact]
    public async Task Aucune_valeur_soumise_n_arrive_dans_les_journaux()
    {
        await Envoyer("iban/validate", "{\"iban\":\"FR1420041010050500013M02606\"}");
        await Envoyer("phone/parse", "{\"number\":\"+221771234567\"}");
        await Envoyer("emv-qr", Qr + ",\"amount\":\"424242\"}");
        await Envoyer("emv-qr", Qr + ",\"amount\":\"424242.5\"}");
        await Envoyer("amounts/vat", "{\"amount\":\"424242\",\"rate\":\"999\",\"decimals\":2}");
        await Envoyer("time/convert", "{\"dateTime\":\"2026-12-25T14:30:00\",\"from\":\"Zone/Secrete\",\"to\":\"UTC\"}");
        await _client.GetAsync("/v1/countries/SECRET?region=SECRET");

        foreach (var valeur in new[] { "20041010", "771234567", "Café", "Cafe", "M-001", "424242", "Secrete", "SECRET" })
        {
            Assert.DoesNotContain(valeur, _serveur.Logs);
        }

        Assert.Contains("GET /v1/countries/{code} 404", _serveur.Logs);
    }

    // Lecture minimale d'un PNG de QRCoder (un bit par point), pour ne pas dépendre de System.Drawing.
    private static string LireImage(byte[] png)
    {
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4));
        int Entier(int position) => (png[position] << 24) | (png[position + 1] << 16) | (png[position + 2] << 8) | png[position + 3];
        var (largeur, hauteur) = (Entier(16), Entier(20));
        Assert.Equal(1, png[24]);
        Assert.InRange(largeur, 256, 512);
        Assert.Equal(largeur, hauteur);

        using var donnees = new MemoryStream();
        for (var i = 8; i < png.Length;)
        {
            var taille = Entier(i);
            if (Encoding.ASCII.GetString(png, i + 4, 4) == "IDAT") donnees.Write(png, i + 8, taille);
            i += taille + 12;
        }

        donnees.Position = 0;
        using var lignes = new MemoryStream();
        using (var zlib = new ZLibStream(donnees, CompressionMode.Decompress)) zlib.CopyTo(lignes);
        var points = lignes.ToArray();
        var pas = (largeur + 7) / 8 + 1;
        var gris = new byte[largeur * hauteur];
        for (var y = 0; y < hauteur; y++)
        {
            Assert.Equal(0, points[y * pas]);
            for (var x = 0; x < largeur; x++)
                gris[y * largeur + x] = (points[y * pas + 1 + x / 8] >> (7 - x % 8) & 1) == 1 ? (byte)255 : (byte)0;
        }

        var source = new RGBLuminanceSource(gris, largeur, hauteur, RGBLuminanceSource.BitmapFormat.Gray8);
        return new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(source))).Text;
    }

    private async Task<JsonNode> LireQr(string champs, string compte = "29080004ABCD", string methode = "010211", string devise = "952")
    {
        var debut = "000201" + methode + compte + "520459995303" + devise + champs + "5802SN5908Boutique6005Dakar6304";
        var (statut, corps) = await Envoyer("emv-qr/parse", JsonSerializer.Serialize(new { payload = debut + EmvQrCode.Checksum(debut) }));
        Assert.Equal(HttpStatusCode.OK, statut);
        return corps;
    }

    [Fact]
    public async Task Un_QR_lu_dit_tout_ce_qui_change_le_paiement()
    {
        var pourboire = await LireQr("54041000550201");
        Assert.Equal(("prompt", null), ((string?)pourboire["tip"]!["kind"], (string?)pourboire["tip"]!["value"]));
        var pourcentage = await LireQr("5404100055020357043.25");
        Assert.Equal(("percentage", "3.25"), ((string?)pourcentage["tip"]!["kind"], (string?)pourcentage["tip"]!["value"]));

        Assert.Equal("1.50", (string?)(await LireQr("540210550202" + "56031.5", devise: "978"))["tip"]!["value"]);

        // Bénéficiaire incomplet : rien n'est inventé.
        Assert.Equal("ABCD", (string?)pourboire["merchantAccount"]!["guid"]);
        Assert.Null(pourboire["merchantAccount"]!["id"]);
        Assert.Null((await LireQr("", compte: "0204ABCD"))["merchantAccount"]);

        Assert.Null(pourboire["additionalData"]);
        Assert.Null((await LireQr("", methode: ""))["mode"]);
        Assert.Equal(("TND", "1.250"), ((string?)(await LireQr("54051.250", devise: "788"))["currency"], (string?)(await LireQr("54051.250", devise: "788"))["amount"]));
        Assert.Equal("12.50", (string?)(await LireQr("540412.5", devise: "978"))["amount"]);

        var inconnue = await LireQr("54041000", devise: "999");
        Assert.Equal((false, "currency"), ((bool)inconnue["valid"]!, (string?)inconnue["reason"]));
        Assert.Null(inconnue["amount"]);
    }

    [Fact]
    public async Task La_reference_de_facture_d_un_QR_est_rendue()
    {
        var debut = "00020101021129080004ABCD5204599953039525802SN5908Boutique6005Dakar62080104F-426304";

        var (_, corps) = await Envoyer("emv-qr/parse", JsonSerializer.Serialize(new { payload = debut + EmvQrCode.Checksum(debut) }));

        Assert.Equal("0104F-42", (string?)corps["additionalData"]);
    }

    [Fact]
    public async Task Tous_les_fuseaux_du_systeme_se_convertissent_meme_a_des_dates_anciennes()
    {
        var fuseaux = TimeZoneInfo.GetSystemTimeZones().Where(zone => zone.HasIanaId).Select(zone => zone.Id).ToList();
        Assert.True(fuseaux.Count > 300);
        string[] dates = ["1900-01-01T12:00:00", "1911-03-10T12:00:00", "1950-07-01T12:00:00", "2200-12-31T12:00:00"];

        // Midi existe partout sauf dans quelques rares changements : seul un 500 serait un défaut.
        var erreurs = new List<string>();
        foreach (var paquet in fuseaux.SelectMany(zone => dates.Select(date => (zone, date))).Chunk(100))
        {
            var statuts = await Task.WhenAll(paquet.Select(async cas =>
                (cas, (await Envoyer("time/convert", JsonSerializer.Serialize(new { dateTime = cas.date, from = cas.zone, to = "Europe/Paris" }))).Statut)));
            erreurs.AddRange(statuts.Where(s => s.Statut != HttpStatusCode.OK).Select(s => $"{s.cas} {s.Statut}"));
        }

        Assert.Empty(erreurs);
    }

    [Theory]
    [InlineData("Europe//Paris")]
    [InlineData("Europe/Paris/")]
    [InlineData("posix/Europe/Paris")]
    [InlineData("right/Europe/Paris")]
    [InlineData("localtime")]
    [InlineData("posixrules")]
    public Task Une_autre_ecriture_du_meme_fuseau_est_refusee(string fuseau)
    {
        return Refuser("time/convert", JsonSerializer.Serialize(new { dateTime = "2026-12-25T14:30:00", from = "UTC", to = fuseau }), "to");
    }

    [Theory]
    [InlineData("iban/validate", "{\"iban\":\"\\ud800\"}")]
    [InlineData("iban/validate", "{\"\\ud800\":\"a\"}")]
    [InlineData("vat/validate", "{\"vatNumber\":\"\\ud800\\u0000\"}")]
    [InlineData("phone/parse", "{\"number\":\"\\ud800\"}")]
    [InlineData("emv-qr/parse", "{\"payload\":\"\\ud800\"}")]
    [InlineData("time/convert", "{\"dateTime\":\"\\ud800\",\"from\":\"\\ud800\",\"to\":\"UTC\"}")]
    public async Task Un_texte_Unicode_invalide_ne_fait_jamais_une_erreur_500(string route, string demande)
    {
        var (statut, corps) = await Envoyer(route, demande);

        Assert.True(statut == HttpStatusCode.BadRequest || (bool?)corps["valid"] == false, $"{statut} {corps.ToJsonString()}");
    }

    [Fact]
    public async Task Un_compte_de_carte_est_reconnu_sans_etre_invente()
    {
        var carte = await LireQr("", compte: "0204ABCD");
        Assert.True((bool)carte["valid"]!, carte.ToJsonString());
        Assert.Null(carte["merchantAccount"]);
        Assert.Equal("ABCD", (string?)(await LireQr("", compte: "51080004ABCD"))["merchantAccount"]!["guid"]);

        Assert.Equal("10", (string?)(await LireQr("540210", devise: "978"))["amount"]);
        Assert.False((bool)(await LireQr("5404100055020357010"))["valid"]!);
        Assert.False((bool)(await LireQr("540410005502035703100"))["valid"]!);
    }

    [Theory]
    [InlineData("application/json;charset=\"utf-8\"", HttpStatusCode.OK)]
    [InlineData("application/json; charset=UTF-8", HttpStatusCode.OK)]
    [InlineData("application/json;charset=foo", HttpStatusCode.UnsupportedMediaType)]
    [InlineData("application/json;charset=", HttpStatusCode.UnsupportedMediaType)]
    [InlineData("application/json;charset=utf-7", HttpStatusCode.UnsupportedMediaType)]
    [InlineData("application/json;charset=utf-16", HttpStatusCode.UnsupportedMediaType)]
    public async Task Le_charset_est_compris_ou_refuse_mais_ne_fait_jamais_une_erreur_500(string type, HttpStatusCode attendu)
    {
        using var contenu = new ByteArrayContent("{\"bic\":\"BNPAFRPP\"}"u8.ToArray());
        contenu.Headers.TryAddWithoutValidation("Content-Type", type);

        Assert.Equal(attendu, (await _client.PostAsync("/v1/bic/validate", contenu)).StatusCode);
    }

    [Theory]
    [InlineData("Pacific/Apia", "2011-12-30T12:00:00")]
    [InlineData("Europe/Moscow", "2011-03-27T02:30:00")]
    [InlineData("Asia/Pyongyang", "2018-05-04T23:45:00")]
    [InlineData("America/New_York", "2026-03-08T02:30:00")]
    public Task Une_heure_sautee_est_refusee_meme_quand_le_pays_change_de_fuseau(string fuseau, string heure)
    {
        return Refuser("time/convert", JsonSerializer.Serialize(new { dateTime = heure, from = fuseau, to = "UTC" }), "dateTime");
    }

    [Theory]
    [InlineData("Europe/Moscow", "2014-10-26T01:30:00", "2014-10-25T21:30:00Z")]
    [InlineData("America/Caracas", "2007-12-09T02:45:00", "2007-12-09T06:45:00Z")]
    [InlineData("America/New_York", "2026-11-01T01:30:00", "2026-11-01T05:30:00Z")]
    public async Task Une_heure_double_est_signalee_et_rend_la_premiere(string fuseau, string heure, string utc)
    {
        var (_, corps) = await Envoyer("time/convert", JsonSerializer.Serialize(new { dateTime = heure, from = fuseau, to = "UTC" }));

        Assert.Equal((true, utc), ((bool?)corps["ambiguous"], (string?)corps["utc"]));
    }

    [Fact]
    public async Task L_ecriture_d_un_fuseau_ne_depend_pas_des_appels_precedents()
    {
        Assert.Equal(HttpStatusCode.OK, (await Envoyer("time/convert", "{\"dateTime\":\"2026-12-25T14:30:00\",\"from\":\"Asia/Tokyo\",\"to\":\"UTC\"}")).Statut);
        await Refuser("time/convert", "{\"dateTime\":\"2026-12-25T14:30:00\",\"from\":\"asia/tokyo\",\"to\":\"UTC\"}", "from");

        // Une mauvaise écriture envoyée en premier ne bloque pas la bonne pour les autres clients
        await Refuser("time/convert", "{\"dateTime\":\"2026-12-25T14:30:00\",\"from\":\"europe/paris\",\"to\":\"UTC\"}", "from");
        await Refuser("time/convert", "{\"dateTime\":\"2026-12-25T14:30:00\",\"from\":\"Europe/Paris\",\"to\":\"utc\"}", "to");
        Assert.Equal(HttpStatusCode.OK, (await Envoyer("time/convert", "{\"dateTime\":\"2026-12-25T14:30:00\",\"from\":\"Europe/Paris\",\"to\":\"UTC\"}")).Statut);
    }

    [Fact]
    public async Task Les_bornes_annoncees_sont_acceptees_et_la_suivante_refusee()
    {
        async Task<HttpStatusCode> Ajouter(string date, int jours, int feries = 0) => (await Envoyer("business-days/add",
            JsonSerializer.Serialize(new { date, days = jours, holidays = Enumerable.Repeat("2026-12-25", feries) }))).Statut;

        Assert.Equal(HttpStatusCode.OK, await Ajouter("2000-01-03", 10000));
        Assert.Equal(HttpStatusCode.BadRequest, await Ajouter("2000-01-03", 10001));
        Assert.Equal(HttpStatusCode.OK, await Ajouter("2026-01-05", 1, 366));
        Assert.Equal(HttpStatusCode.BadRequest, await Ajouter("2026-01-05", 1, 367));
        Assert.Equal(HttpStatusCode.OK, await Ajouter("1900-01-01", 0));
        Assert.Equal(HttpStatusCode.OK, await Ajouter("2200-12-30", 1));          // arrive au 31, dernier jour accepté
        Assert.Equal(HttpStatusCode.BadRequest, await Ajouter("2200-12-31", 1));
        Assert.Equal(HttpStatusCode.OK, await Ajouter("1900-01-02", -1));
        Assert.Equal(HttpStatusCode.BadRequest, await Ajouter("1900-01-01", -1));
    }

    [Fact]
    public async Task Une_cle_limitee_repasse_apres_l_attente_annoncee()
    {
        using var client = _serveur.ClientWith(_serveur.Keys.Create("bavarde"));
        var reponses = await Task.WhenAll(Enumerable.Range(0, 120).Select(_ => client.GetAsync("/v1/countries/SN")));
        var refus = reponses.First(reponse => reponse.StatusCode == HttpStatusCode.TooManyRequests);
        Assert.True(refus.Headers.RetryAfter!.Delta >= TimeSpan.FromSeconds(1));

        await Task.Delay(TimeSpan.FromSeconds(2));

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/v1/countries/SN")).StatusCode);
    }

    [Fact]
    public async Task Un_QR_ne_se_cree_ni_dans_un_pays_inexistant_ni_sans_reseau()
    {
        await Refuser("emv-qr", Qr.Replace("\"SN\"", "\"ZZ\"") + "}", "countryCode");
        await Refuser("emv-qr", Qr.Replace("sn.exemple", " ") + "}", "merchantAccount.guid");
    }
}
