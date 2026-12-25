using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Kalyxo.Tessera.Web;

/// <summary>Rubrique du menu.</summary>
public enum Section { Services, Documentation, Library, Status, Account }

/// <param name="French">Page en français, sinon en anglais.</param>
/// <param name="Section">Rubrique en cours dans le menu.</param>
/// <param name="Title">Titre de l'onglet.</param>
/// <param name="FrenchUrl">Adresse de la version française.</param>
/// <param name="EnglishUrl">Adresse de la version anglaise.</param>
public sealed record PageHead(bool French, Section Section, string Title, string FrenchUrl, string EnglishUrl);

/// <summary>
/// En-tête, menu et pied communs à toutes les pages de Tessera, qu'elles soient servies par l'API ou écrites pour le site.
/// Aucune n'a d'attribut « style » : les politiques de sécurité les bloquent.
/// </summary>
public static class Layout
{
    public const string Brand = "https://kalyxo.cc/";
    public const string Site = "https://kalyxo.cc/tessera/";
    public const string Api = "https://api.kalyxo.cc";
    public const string Mail = "hello@kalyxo.cc";

    public static string Style { get; } = ReadStyle();

    // Seule la feuille de style de la page est permise, par son empreinte
    private static readonly string SecurityPolicy =
        "default-src 'none'; base-uri 'none'; frame-ancestors 'none'; style-src 'sha256-"
        + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Style))) + "'; form-action ";

    /// <summary>Page servie par l'API : la feuille de style est dans la page, sans aucune autre ressource.</summary>
    public static IResult Html(HttpContext context, PageHead head, string body, int status = StatusCodes.Status200OK, bool hasForms = false)
    {
        context.Response.Headers.ContentSecurityPolicy = SecurityPolicy + (hasForms ? "'self'" : "'none'");
        // « no-referrer » ferait envoyer « Origin: null » aux formulaires, donc refuser chacun d'eux
        context.Response.Headers["Referrer-Policy"] = "same-origin";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.Vary = "Accept, Accept-Language";
        return Results.Content(Render(head, "<style>" + Style + "</style>", body), "text/html; charset=utf-8", Encoding.UTF8, status);
    }

    /// <param name="head">Titre, langue et rubrique.</param>
    /// <param name="links">Feuille de style et icône.</param>
    /// <param name="body">Contenu, balise main comprise, avec l'identifiant « content ».</param>
    public static string Render(PageHead head, string links, string body)
    {
        var french = head.French;
        var lang = french ? "fr" : "en";
        var home = french ? Site : Site + "en/";
        (Section Section, string Label, string Url)[] menu =
        [
            (Section.Services, "Services", home),
            (Section.Documentation, "Documentation", $"{Api}/docs?lang={lang}"),
            (Section.Library, french ? "Bibliothèque .NET" : ".NET library", home + "reference.html"),
            (Section.Status, french ? "État" : "Status", $"{Api}/health?lang={lang}"),
        ];

        var html = new StringBuilder();
        html.Append("<!doctype html><html lang=\"").Append(lang).Append("\"><head><meta charset=\"utf-8\">")
            .Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>").Append(Encode(head.Title))
            .Append("</title>").Append(links).Append("</head><body><a class=\"skip\" href=\"#content\">")
            .Append(french ? "Aller au contenu" : "Skip to content")
            .Append("</a><header class=\"top\"><div class=\"w\"><a class=\"brand\" href=\"").Append(home).Append("\">Tessera<span>")
            .Append(french ? "par Kalyxo" : "by Kalyxo").Append("</span></a><nav aria-label=\"").Append(french ? "Principal" : "Main").Append("\">");
        foreach (var (section, label, url) in menu)
            html.Append(Link(url, label, section == head.Section ? " aria-current=\"page\"" : ""));

        var isAccount = head.Section == Section.Account;
        html.Append("</nav><div class=\"lang\">")
            .Append(Link($"{Api}/compte?lang={lang}", french ? "Mon compte" : "My account", " class=\"mine\"" + (isAccount ? " aria-current=\"page\"" : "")))
            .Append(Link(head.FrenchUrl, "FR", " lang=\"fr\" aria-label=\"Français\"" + (french ? " aria-current=\"true\"" : "")))
            .Append(Link(head.EnglishUrl, "EN", " lang=\"en\" aria-label=\"English\"" + (french ? "" : " aria-current=\"true\"")))
            .Append("</div></div></header>").Append(body).Append("<footer class=\"foot\"><div class=\"w\"><span>")
            .Append(french ? "Tessera, un service Kalyxo" : "Tessera, a Kalyxo service").Append("</span>")
            .Append(Link(Brand, "kalyxo.cc")).Append(Link(menu[3].Url, french ? "État du service" : "Service status"))
            .Append(Link($"{Api}/compte/donnees?lang={lang}", french ? "Vos données" : "Your data")).Append(Link("mailto:" + Mail, Mail)).Append("</div></footer></body></html>");
        return html.ToString();
    }

    /// <summary>Langue demandée par l'adresse (?lang=fr), sinon par le navigateur ; anglais par défaut.</summary>
    public static bool IsFrench(HttpRequest request)
    {
        var asked = request.Query["lang"].ToString();
        if (asked is "fr" or "en")
            return asked == "fr";

        var preferred = request.GetTypedHeaders().AcceptLanguage
            .OrderByDescending(language => language.Quality ?? 1)
            .Select(language => language.Value.ToString().Split('-')[0].ToLowerInvariant())
            .FirstOrDefault(language => language is "fr" or "en");
        return preferred == "fr";
    }

    public static string Link(string url, string label, string attributes = "")
    {
        return $"<a href=\"{Encode(url)}\"{attributes}>{Encode(label)}</a>";
    }

    public static string Encode(string text) => WebUtility.HtmlEncode(text);

    private static string ReadStyle()
    {
        using var stream = typeof(Layout).Assembly.GetManifestResourceStream("pages.css")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
