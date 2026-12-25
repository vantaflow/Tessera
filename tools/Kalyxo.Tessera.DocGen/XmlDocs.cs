using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Kalyxo.Tessera.DocGen;

/// <summary>
/// Lit le fichier XML de documentation produit par le compilateur et rend chaque commentaire en HTML.
/// </summary>
internal sealed class XmlDocs
{
    private readonly Dictionary<string, XElement> _members;

    public XmlDocs(string path)
    {
        _members = XDocument.Load(path, LoadOptions.PreserveWhitespace)
            .Descendants("member")
            .Where(member => member.Attribute("name") != null)
            .GroupBy(member => member.Attribute("name")!.Value)
            .ToDictionary(group => group.Key, group => group.First());
    }

    public string Summary(string id) => Html(Find(id, "summary"));

    public string Returns(string id) => Html(Find(id, "returns"));

    public string Remarks(string id) => Html(Find(id, "remarks"));

    public string Param(string id, string name)
    {
        var element = _members.GetValueOrDefault(id)?.Elements("param")
            .FirstOrDefault(param => param.Attribute("name")?.Value == name);
        return Html(element);
    }

    /// <summary>Texte brut du résumé, pour l'index de recherche et les listes.</summary>
    public string PlainSummary(string id)
    {
        // Depuis la version HTML, qui écrit le nom des membres cités ; seules ses balises partent
        return WebUtility.HtmlDecode(Regex.Replace(Html(Find(id, "summary")), "<[^>]+>", "", RegexOptions.None, TimeSpan.FromSeconds(1)));
    }

    private XElement? Find(string id, string name) => _members.GetValueOrDefault(id)?.Element(name);

    private static string Html(XElement? element)
    {
        if (element == null)
            return "";

        var html = new StringBuilder();
        foreach (var node in element.Nodes())
        {
            Append(html, node);
        }

        return Collapse(html.ToString());
    }

    private static void Append(StringBuilder html, XNode node)
    {
        if (node is XText text)
        {
            html.Append(WebUtility.HtmlEncode(text.Value));
            return;
        }

        if (node is not XElement element)
            return;

        switch (element.Name.LocalName)
        {
            case "c":
            case "code":
                html.Append("<code>").Append(WebUtility.HtmlEncode(element.Value)).Append("</code>");
                break;
            case "see":
            case "seealso":
            case "paramref":
            case "typeparamref":
                html.Append("<code>").Append(WebUtility.HtmlEncode(ReferenceName(element))).Append("</code>");
                break;
            case "para":
                html.Append("<br><br>");
                foreach (var child in element.Nodes())
                    Append(html, child);
                break;
            default:
                foreach (var child in element.Nodes())
                    Append(html, child);
                break;
        }
    }

    // « T:Espace.Type » ou « M:Espace.Type.Methode(…) » devient « Type » ou « Type.Methode ».
    private static string ReferenceName(XElement element)
    {
        var target = element.Attribute("cref")?.Value ?? element.Attribute("name")?.Value
            ?? element.Attribute("langword")?.Value ?? element.Value;
        var colon = target.IndexOf(':');
        var kind = colon == 1 ? target[0] : ' ';
        var name = colon == 1 ? target.Substring(2) : target;
        var parenthesis = name.IndexOf('(');
        if (parenthesis >= 0)
            name = name.Substring(0, parenthesis);

        var parts = name.Split('.');
        return kind == 'T' || parts.Length < 2 ? parts[^1] : parts[^2] + "." + parts[^1];
    }

    private static string Collapse(string text)
    {
        return string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
