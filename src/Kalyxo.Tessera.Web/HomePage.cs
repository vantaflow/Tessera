using System.Text;
using Kalyxo.Tessera.Core.Utilities;
using QRCoder;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// Accueil du site : une mosaïque où chaque tuile est un service, avec une vraie valeur, et mène à sa documentation.
/// </summary>
public static class HomePage
{
    private sealed record Tile(string Color, string Anchor, string Title, string TitleEn, string Input, string InputEn, string Output, string OutputEn, bool Wide = false);

    private static readonly Tile[] Tiles =
    [
        new("", "post-v1-iban-validate", "IBAN", "IBAN", "MA64 0115 1900 0001 2050 0053 4921", "MA64 0115 1900 0001 2050 0053 4921", "valide, compte marocain", "valid, Moroccan account", true),
        new("", "post-v1-bic-validate", "BIC", "BIC", "BNPAFRPP", "BNPAFRPP", "valide, France", "valid, France"),
        new("", "post-v1-vat-validate", "Numéro de TVA", "VAT number", "FR40303265045", "FR40303265045", "clé vérifiée", "check digits verified"),
        new("", "post-v1-phone-parse", "Téléphone", "Phone number", "06 12 34 56 78", "06 12 34 56 78", "+212 6 12 34 56 78, mobile", "+212 6 12 34 56 78, mobile"),
        new(" sky", "get-v1-countries", "Liste des pays", "Countries", "Maghreb", "Maghreb", "4 pays", "4 countries"),
        new(" sky", "get-v1-countries-code", "Pays", "Country", "SN", "SN", "Sénégal, XOF, +221", "Senegal, XOF, +221"),
        new(" sky", "get-v1-currencies-code-countries", "Devise", "Currency", "TND", "TND", "3 décimales, Tunisie", "3 decimals, Tunisia"),
        new(" night", "post-v1-emv-qr", "Créer un QR", "Create a QR code", "1000 XOF", "1000 XOF", "QR EMVCo, image PNG", "EMVCo code, PNG image", true),
        new(" night", "post-v1-emv-qr-parse", "Lire un QR", "Read a QR code", "00020101…", "00020101…", "montant, bénéficiaire, pourboire", "amount, payee, tip"),
        new(" sand", "post-v1-amounts-vat", "TVA", "VAT", "1000 à 19,25 %", "1000 at 19.25%", "193, soit 1193", "193, so 1193"),
        new(" sand", "post-v1-amounts-round", "Arrondi", "Rounding", "2.345", "2.345", "2.35", "2.35"),
        new("", "post-v1-business-days-add", "Ajouter des jours ouvrés", "Add business days", "24 déc. + 1", "24 Dec + 1", "lundi 28", "Monday 28"),
        new("", "post-v1-business-days-count", "Compter des jours ouvrés", "Count business days", "21 au 28 déc.", "21 to 28 Dec", "4 jours", "4 days"),
        new("", "post-v1-time-convert", "Changer de fuseau", "Convert a time", "14:30 Paris", "14:30 Paris", "19:00 Kolkata", "19:00 Kolkata"),
    ];

    /// <summary>Corps de la page, balise main comprise.</summary>
    public static string Body(bool french)
    {
        var docs = $"{Layout.Api}/docs?lang={(french ? "fr" : "en")}";
        var html = new StringBuilder("<main class=\"w\" id=\"content\"><section class=\"hero\"><div>");
        html.Append(french
            ? "<h1>Vérifiez un&nbsp;IBAN, un&nbsp;téléphone, un&nbsp;QR&nbsp;de&nbsp;paiement. En&nbsp;un&nbsp;appel.</h1><p>Tessera contrôle les données de paiement de vos applications : comptes, numéros, montants et dates, du Maroc au Sénégal et partout en Europe.</p>"
            : "<h1>Check an&nbsp;IBAN, a&nbsp;phone&nbsp;number, a&nbsp;payment&nbsp;QR&nbsp;code. In&nbsp;one&nbsp;call.</h1><p>Tessera checks the payment data of your applications: accounts, numbers, amounts and dates, from Morocco to Senegal and all over Europe.</p>");
        html.Append("<div class=\"actions\"><a class=\"btn main\" href=\"").Append(docs).Append("\">").Append(french ? "Lire la documentation" : "Read the documentation")
            .Append("</a><a class=\"btn\" href=\"mailto:").Append(Layout.Mail).Append("\">").Append(french ? "Demander une clé d’accès" : "Ask for an access key")
            .Append("</a></div></div><pre class=\"panel\" tabindex=\"0\"><i>POST /v1/iban/validate</i>\n{ <b>\"iban\"</b>: \"MA64 0115 1900 0001 2050 0053 4921\" }\n\n<i>")
            .Append(french ? "Réponse" : "Response")
            .Append("</i>\n{\n  <b>\"valid\"</b>: true,\n  <b>\"reason\"</b>: null,\n  <b>\"countryCode\"</b>: \"MA\",\n  <b>\"inRegistry\"</b>: false,\n  <b>\"formatted\"</b>: \"MA64 0115 1900 0001 2050 0053 4921\"\n}</pre></section>")
            .Append("<section class=\"serv\"><h2>").Append(french ? "Quatorze services, une seule clé" : "Fourteen services, one key").Append("</h2><div class=\"mosaic\">");
        foreach (var tile in Tiles)
            html.Append(Draw(tile, french, docs));

        return html.Append("</div></section>").Append(french ? RestInFrench : RestInEnglish).Append("</main>").ToString();
    }

    private static string Draw(Tile tile, bool french, string docs)
    {
        var words = $"<h3>{(french ? tile.Title : tile.TitleEn)}</h3><span class=\"mono\">{(french ? tile.Input : tile.InputEn)}</span><strong>{(french ? tile.Output : tile.OutputEn)}</strong>";
        var isQr = tile.Anchor == "post-v1-emv-qr";
        return $"<a class=\"tile{tile.Color}{(tile.Wide ? " wide" : "")}{(isQr ? " duo" : "")}\" href=\"{docs}#{tile.Anchor}\">"
            + (isQr ? $"<span>{words}</span>{QrImage(french)}" : words) + "</a>";
    }

    // Un vrai code, écrit par le moteur
    private static string QrImage(bool french)
    {
        var payload = EmvQrCode.Write(new EmvPaymentData
        {
            MerchantName = "Cafe Elegant", MerchantCity = "Dakar", CountryCode = "SN", CurrencyCode = "952", MerchantCategoryCode = "0000",
            MerchantGuid = "com.example", MerchantIdentifier = "M-001", Amount = 1000
        });
        using var generator = new QRCodeGenerator();
        var modules = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M).ModuleMatrix;
        var path = new StringBuilder();
        for (var y = 0; y < modules.Count; y++)
        {
            for (var x = 0; x < modules.Count; x++)
            {
                if (modules[y][x])
                    path.Append($"M{x} {y}h1v1h-1z");
            }
        }

        var label = french ? "QR de paiement de 1000 XOF" : "Payment QR code of 1000 XOF";
        return $"<svg viewBox=\"0 0 {modules.Count} {modules.Count}\" shape-rendering=\"crispEdges\" role=\"img\" aria-label=\"{label}\"><path d=\"{path}\" fill=\"#131419\"/></svg>";
    }

    private const string RestInFrench = """
        <section class="sec"><h2>Commencer</h2><ol class="steps">
        <li><h3>1. Demandez une clé</h3><p>Écrivez à <a href="mailto:hello@kalyxo.cc">hello@kalyxo.cc</a> en nommant votre application.</p></li>
        <li><h3>2. Appelez depuis votre serveur</h3><p>La clé voyage dans l’en-tête <code>Authorization</code>. Ne la mettez jamais dans une application mobile.</p></li>
        <li><h3>3. Lisez la réponse</h3><p>Une valeur fausse rend <code>valid: false</code> avec son motif : clé, longueur, pays ou format.</p></li>
        </ol></section>
        <section class="sec"><h2>Ce que vous pouvez attendre</h2><dl class="facts">
        <div><dt>Vos données ne restent pas</dt><dd>Les valeurs que vous envoyez ne sont ni enregistrées, ni écrites dans les journaux.</dd></div>
        <div><dt>Aucun montant arrondi en silence</dt><dd>Les montants sont du texte. Trop précis pour sa devise, un montant est refusé.</dd></div>
        <div><dt>Le Maroc et l’Afrique de l’Ouest inclus</dt><dd>22 pays absents du registre officiel des IBAN sont reconnus, et signalés comme tels.</dd></div>
        <div><dt>Des limites dites clairement</dt><dd>Un IBAN ou un numéro de TVA valide peut n’appartenir à personne : Tessera ne contacte ni banque, ni administration.</dd></div>
        </dl></section>
        """;

    private const string RestInEnglish = """
        <section class="sec"><h2>Get started</h2><ol class="steps">
        <li><h3>1. Ask for a key</h3><p>Write to <a href="mailto:hello@kalyxo.cc">hello@kalyxo.cc</a> with the name of your application.</p></li>
        <li><h3>2. Call from your server</h3><p>The key goes in the <code>Authorization</code> header. Never put it in a mobile application.</p></li>
        <li><h3>3. Read the answer</h3><p>A wrong value gives <code>valid: false</code> with its reason: check digits, length, country or format.</p></li>
        </ol></section>
        <section class="sec"><h2>What to expect</h2><dl class="facts">
        <div><dt>Your data does not stay</dt><dd>The values you send are neither stored nor written to the logs.</dd></div>
        <div><dt>No amount is rounded in silence</dt><dd>Amounts are strings. An amount more precise than its currency is refused.</dd></div>
        <div><dt>Morocco and West Africa included</dt><dd>22 countries missing from the official IBAN registry are supported, and marked as such.</dd></div>
        <div><dt>Limits stated plainly</dt><dd>A valid IBAN or VAT number may belong to no one: Tessera contacts no bank and no administration.</dd></div>
        </dl></section>
        """;
}
