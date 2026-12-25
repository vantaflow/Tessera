using System.Globalization;
using System.Text;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// État du service, à la même adresse pour tous : une page pour un navigateur, du JSON pour un programme.
/// </summary>
public static class HealthPage
{
    private const string Check = "<path d=\"M18 33l10 10 19-21\" stroke-width=\"6\"/>";
    private const string Warning = "<path d=\"M32 16v20M32 46v1\" stroke-width=\"7\"/>";

    private static readonly DateTime Started = DateTime.UtcNow;

    public static bool IsAskedBy(HttpRequest request)
    {
        return request.GetTypedHeaders().Accept.Any(type => type.MediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase));
    }

    public static IResult Write(HttpContext context, bool isHealthy)
    {
        var french = Layout.IsFrench(context.Request);
        var (title, lead) = Words(french, isHealthy);
        var rows = new StringBuilder();
        Row(rows, french ? "Réponse de l’API" : "API", french ? "En marche" : "Working", "ok");
        Row(rows, french ? "Clés d’accès" : "Access keys", Keys(french, isHealthy), isHealthy ? "ok" : "ko");
        Row(rows, "Version", TesseraApp.Version.Split('+')[0]);
        Row(rows, french ? "En service depuis" : "Running since", Date(Started, french, "HH:mm"));
        Row(rows, french ? "Vérifié" : "Checked", Date(DateTime.UtcNow, french, "HH:mm:ss"));

        var again = $"<a class=\"btn main\" href=\"/health?lang={(french ? "fr" : "en")}\">{(french ? "Vérifier de nouveau" : "Check again")}</a>";
        var json = french ? "Un programme reçoit la même réponse en JSON." : "A program gets the same answer in JSON.";
        var write = french ? "Nous écrire" : "Write to us";
        var second = isHealthy ? $"<p>{json}</p>" : $"<a class=\"btn\" href=\"mailto:{Layout.Mail}\">{write}</a>";
        var body = Body(isHealthy, title, lead, $"<dl class=\"rows\">{rows}</dl><div class=\"actions\">{again}{second}</div>");

        context.Response.Headers.CacheControl = "no-store";
        return Layout.Html(context, new PageHead(french, Section.Status, title + " · Tessera", "/health?lang=fr", "/health?lang=en"), body,
            isHealthy ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
    }

    /// <summary>Page montrée par Caddy quand l'API est arrêtée : elle ne peut pas choisir la langue, elle porte les deux.</summary>
    public static string Stopped(string links)
    {
        var body = Body(false, "L’API ne répond pas",
            "Elle redémarre ou elle est arrêtée. Une mise à jour dure quelques secondes : vérifiez de nouveau dans un instant.",
            "<p class=\"lead\" lang=\"en\">The API is not responding. It is restarting or stopped: check again in a moment.</p>"
            + "<div class=\"actions\"><a class=\"btn main\" href=\"/health\">Vérifier de nouveau</a>"
            + $"<a class=\"btn\" href=\"mailto:{Layout.Mail}\">Nous écrire</a></div>");
        return Layout.Render(new PageHead(true, Section.Status, "L’API ne répond pas · Tessera", "/health?lang=fr", "/health?lang=en"), links, body);
    }

    private static string Body(bool isHealthy, string title, string lead, string rest)
    {
        return "<main class=\"w\" id=\"content\"><div class=\"state\"><div class=\"big\">"
            + "<svg width=\"64\" height=\"64\" viewBox=\"0 0 64 64\" fill=\"none\" stroke=\"#fff\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\">"
            + $"<rect width=\"64\" height=\"64\" rx=\"8\" stroke=\"none\" fill=\"{(isHealthy ? "#1C6B45" : "#A3271F")}\"/>{(isHealthy ? Check : Warning)}</svg>"
            + $"<h1>{title}</h1></div><p class=\"lead\">{lead}</p>{rest}</div></main>";
    }

    private static (string Title, string Lead) Words(bool french, bool isHealthy)
    {
        return (french, isHealthy) switch
        {
            (true, true) => ("Tout fonctionne", "L’API répond et accepte vos clés d’accès."),
            (false, true) => ("Everything is working", "The API answers and accepts your access keys."),
            (true, false) => ("L’API est indisponible",
                "Elle répond, mais ne peut pas lire les clés d’accès : vos appels échouent. Réessayez dans quelques minutes, vos clés restent les mêmes."),
            (false, false) => ("The API is unavailable",
                "It answers, but cannot read the access keys: your calls fail. Try again in a few minutes, your keys stay the same.")
        };
    }

    private static string Keys(bool french, bool isHealthy)
    {
        if (isHealthy)
            return french ? "En marche" : "Working";

        return french ? "En panne" : "Down";
    }

    private static void Row(StringBuilder rows, string label, string value, string state = "")
    {
        rows.Append($"<div><dt>{label}</dt><dd{(state.Length > 0 ? $" class=\"{state}\"" : "")}>{value}</dd></div>");
    }

    private static string Date(DateTime utc, bool french, string time)
    {
        return utc.ToString("d MMMM yyyy, " + time, CultureInfo.GetCultureInfo(french ? "fr-FR" : "en-GB")) + " UTC";
    }
}
