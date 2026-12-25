using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Kalyxo.Tessera.Core.Utilities;
using Kalyxo.Tessera.DocGen;
using Kalyxo.Tessera.Web;

// Génère le site statique de référence du moteur Tessera.
// Usage : dotnet run --project tools/Kalyxo.Tessera.DocGen -- <dossier de sortie> [--strict]
// Avec --strict, le programme échoue si un membre public n'a pas de description.

if (args.Length == 0)
{
    await Console.Error.WriteLineAsync("Usage : Kalyxo.Tessera.DocGen <dossier de sortie> [--strict]");
    return 2;
}

var output = Path.GetFullPath(args[0]);
var strict = args.Contains("--strict");
var assembly = typeof(ValidationUtils).Assembly;
var docs = new XmlDocs(Path.ChangeExtension(assembly.Location, ".xml"));
var version = assembly.GetName().Version?.ToString(3) ?? "";

// UTF-8 sans marque d'ordre d'octets : certains lecteurs de JSON la refusent
var Utf8SansBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

const BindingFlags Declared = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

var types = assembly.GetExportedTypes()
    .Where(type => !type.IsNested && !typeof(Delegate).IsAssignableFrom(type))
    .OrderBy(type => type.Name, StringComparer.Ordinal)
    .ToList();

var undocumented = new List<string>();
var searchIndex = new List<object>();

var listed = Catalog.Domains.SelectMany(domain => domain.Entries).Select(entry => entry.Name).ToList();
undocumented.AddRange(types.Select(type => type.Name).Except(listed).Select(name => name + " (absente de Catalog.cs)"));
undocumented.AddRange(listed.Except(types.Select(type => type.Name)).Select(name => name + " (n'existe plus, à retirer de Catalog.cs)"));

Directory.CreateDirectory(Path.Combine(output, "en"));
await File.WriteAllTextAsync(Path.Combine(output, "style.css"), Layout.Style, Utf8SansBom);
foreach (var asset in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "assets")))
{
    File.Copy(asset, Path.Combine(output, Path.GetFileName(asset)), overwrite: true);
}

foreach (var type in types)
{
    var body = $"<div class=\"w cols\">{Side(type.Name)}<main class=\"content\" id=\"content\">{TypePage(type)}</main></div>";
    await Write(FileName(type), new PageHead(false, Section.Library, type.Name + " · Tessera", "reference.html", "en/reference.html"), "", body);
}

foreach (var (french, folder, root) in new[] { (true, "", ""), (false, "en/", "../") })
{
    await Write(folder + "index.html",
        new PageHead(french, Section.Services, french ? "Tessera : contrôle des données de paiement" : "Tessera: checks for payment data", root + "index.html", root + "en/index.html"),
        root, HomePage.Body(french));
    await Write(folder + "reference.html",
        new PageHead(french, Section.Library, french ? "Bibliothèque .NET · Tessera" : ".NET library · Tessera", root + "reference.html", root + "en/reference.html"),
        root, ReferencePage(french, root));
}

// Montrée par Caddy à l'adresse de l'API : ses liens doivent être complets
await File.WriteAllTextAsync(Path.Combine(output, "arret.html"), HealthPage.Stopped(Links(Layout.Site)), Utf8SansBom);
await File.WriteAllTextAsync(
    Path.Combine(output, "search-index.json"),
    JsonSerializer.Serialize(searchIndex, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
    Utf8SansBom);

Console.WriteLine($"{types.Count} types, {searchIndex.Count} membres, {undocumented.Count} sans description → {output}");
foreach (var member in undocumented)
{
    Console.WriteLine("  sans description : " + member);
}

return strict && undocumented.Count > 0 ? 1 : 0;

static string FileName(Type type) => type.Name.Replace('`', '-') + ".html";

static string Encode(string text) => WebUtility.HtmlEncode(text);

string Described(string html, string member)
{
    if (html.Length == 0)
        undocumented.Add(member);

    return html.Length == 0 ? "<span class=\"missing\">No description yet.</span>" : html;
}

static string Kind(Type type)
{
    if (type.IsEnum) return "enum";
    if (type.IsInterface) return "interface";
    if (type.IsAbstract && type.IsSealed) return "static class";
    return "class";
}

static List<MethodInfo> Methods(Type type)
{
    return type.GetMethods(Declared)
        .Where(method => !method.IsSpecialName && method.GetCustomAttribute<CompilerGeneratedAttribute>() == null)
        .OrderBy(method => method.Name, StringComparer.Ordinal)
        .ThenBy(method => method.GetParameters().Length)
        .ToList();
}

string ReferencePage(bool french, string root)
{
    var html = new StringBuilder("<main class=\"w narrow\" id=\"content\"><div class=\"intro\"><h1>");
    html.Append(french ? "Bibliothèque .NET" : ".NET library").Append("</h1><p class=\"lead\">");
    html.Append(french
        ? $"Le moteur de l’API, à utiliser directement dans un projet C#. Version {version}. Le détail des classes est en anglais."
        : $"The engine of the API, to use directly in a C# project. Version {version}.");
    html.Append("</p>").Append(Search(french, root)).Append("</div><div id=\"browse\">");
    foreach (var domain in Catalog.Domains)
    {
        html.Append("<section class=\"domain\"><h2>").Append(Encode(french ? domain.French : domain.English)).Append("</h2><ul>");
        foreach (var entry in domain.Entries)
            html.Append("<li>").Append(Layout.Link(root + entry.Name + ".html", entry.Name)).Append(Encode(french ? entry.French : entry.English)).Append("</li>");
        html.Append("</ul></section>");
    }

    return html.Append("</div></main>").ToString();
}

// Le même champ partout ; search.js masque « browse » pendant une recherche
static string Search(bool french, string root)
{
    return "<div class=\"find\"><label for=\"search\">" + (french ? "Chercher une classe ou une méthode" : "Search a class or a method")
        + $"</label><input id=\"search\" type=\"search\" autocomplete=\"off\" data-root=\"{root}\" placeholder=\"{(french ? "IsValidIban, currency, phone…" : "IsValidIban, currency, phone…")}\"></div>"
        + "<div id=\"results\" role=\"status\" hidden></div>";
}

static string Side(string current)
{
    var html = new StringBuilder("<nav class=\"side\" aria-label=\"Classes\">").Append(Search(false, "")).Append("<div id=\"browse\">");
    foreach (var domain in Catalog.Domains)
    {
        html.Append("<h2>").Append(Encode(domain.English)).Append("</h2><ul>");
        foreach (var entry in domain.Entries)
            html.Append("<li>").Append(Layout.Link(entry.Name + ".html", entry.Name, " class=\"mono\"" + (entry.Name == current ? " aria-current=\"page\"" : ""))).Append("</li>");
        html.Append("</ul>");
    }

    return html.Append("</div></nav>").ToString();
}

string TypePage(Type type)
{
    var html = new StringBuilder();
    html.Append($"<h1 class=\"mono\">{Encode(type.Name)}</h1>");
    html.Append("<p class=\"lead\">").Append(Described(docs.Summary(DocIds.OfType(type)), type.Name)).Append("</p>");

    var remarks = docs.Remarks(DocIds.OfType(type));
    if (remarks.Length > 0)
        html.Append("<div class=\"note\">").Append(remarks).Append("</div>");

    html.Append($"<p><code>{Kind(type)}</code> in <code>{Encode(type.Namespace ?? "")}</code></p>");
    var examples = Catalog.Examples(type.Name);
    if (examples.Count > 0)
    {
        html.Append("<pre class=\"panel\" tabindex=\"0\">");
        html.Append(string.Join("\n\n", examples.Select(example => Encode(example.Code) + ";\n<i>// " + Encode(example.Result) + "</i>")));
        html.Append("</pre>");
    }

    if (type.IsEnum)
    {
        html.Append("<h2>Values</h2><ul class=\"values\">");
        foreach (var name in Enum.GetNames(type))
            html.Append("<li><code>").Append(Encode(name)).Append("</code></li>");
        html.Append("</ul>");
        return html.ToString();
    }

    var fields = type.GetFields(Declared).Where(field => !field.IsSpecialName).OrderBy(field => field.Name, StringComparer.Ordinal).ToList();
    var properties = type.GetProperties(Declared).OrderBy(property => property.Name, StringComparer.Ordinal).ToList();
    var methods = Methods(type);

    if (methods.Count > 0)
    {
        html.Append("<h2>Methods</h2><p class=\"names\">");
        html.Append(string.Join(" ", methods.Select(method => method.Name).Distinct().Select(name => Layout.Link("#" + name, name))));
        html.Append("</p>");
    }

    if (fields.Count > 0)
    {
        html.Append("<h2>Fields</h2>");
        foreach (var field in fields)
            html.Append(Member(type, field.Name, Signatures.Of(field), DocIds.OfField(field), Array.Empty<ParameterInfo>(), firstOfName: true));
    }

    if (properties.Count > 0)
    {
        html.Append("<h2>Properties</h2>");
        foreach (var property in properties)
            html.Append(Member(type, property.Name, Signatures.Of(property), DocIds.OfProperty(property), Array.Empty<ParameterInfo>(), firstOfName: true));
    }

    if (methods.Count > 0)
    {
        html.Append("<h2>Method details</h2>");
        var seen = new HashSet<string>();
        foreach (var method in methods)
            html.Append(Member(type, method.Name, Signatures.Of(method), DocIds.OfMethod(method), method.GetParameters(), seen.Add(method.Name)));
    }

    return html.ToString();
}

string Member(Type type, string name, string signature, string id, ParameterInfo[] parameters, bool firstOfName)
{
    var html = new StringBuilder();
    var anchor = firstOfName ? $" id=\"{Encode(name)}\"" : "";
    html.Append($"<section class=\"member\"{anchor}>");
    html.Append($"<h3><a href=\"#{Encode(name)}\">{Encode(name)}</a></h3>");
    html.Append("<pre class=\"sig\" tabindex=\"0\"><code>").Append(Encode(signature)).Append("</code></pre>");
    html.Append("<p>").Append(Described(docs.Summary(id), type.Name + "." + name)).Append("</p>");

    var described = parameters.Select(parameter => (parameter.Name!, Text: docs.Param(id, parameter.Name!))).Where(p => p.Text.Length > 0).ToList();
    if (described.Count > 0)
    {
        html.Append("<dl class=\"kv\">");
        foreach (var (parameterName, text) in described)
            html.Append("<dt><code>").Append(Encode(parameterName)).Append("</code></dt><dd>").Append(text).Append("</dd>");
        html.Append("</dl>");
    }

    var returns = docs.Returns(id);
    if (returns.Length > 0)
        html.Append("<p><strong>Returns.</strong> ").Append(returns).Append("</p>");

    var remarks = docs.Remarks(id);
    if (remarks.Length > 0)
        html.Append("<div class=\"note\">").Append(remarks).Append("</div>");

    html.Append("</section>");

    if (firstOfName)
        searchIndex.Add(new { n = type.Name + "." + name, u = FileName(type) + "#" + name, s = docs.PlainSummary(id) });

    return html.ToString();
}

Task Write(string file, PageHead head, string root, string body)
{
    return File.WriteAllTextAsync(Path.Combine(output, file), Layout.Render(head, Links(root), body + $"<script src=\"{root}search.js\" defer></script>"), Utf8SansBom);
}

static string Links(string root)
{
    return $"<link rel=\"stylesheet\" href=\"{root}style.css\"><link rel=\"icon\" href=\"{root}favicon.svg\" type=\"image/svg+xml\">";
}
