using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Kalyxo.Tessera.Core.Utilities;
using Kalyxo.Tessera.DocGen;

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

Directory.CreateDirectory(output);
foreach (var asset in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "assets")))
{
    File.Copy(asset, Path.Combine(output, Path.GetFileName(asset)), overwrite: true);
}

foreach (var type in types)
{
    await File.WriteAllTextAsync(Path.Combine(output, FileName(type)), Page(type.Name, TypePage(type)), Utf8SansBom);
}

await File.WriteAllTextAsync(Path.Combine(output, "index.html"), Page("Reference", HomePage()), Utf8SansBom);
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

string HomePage()
{
    var html = new StringBuilder();
    html.Append("<h1>Tessera reference</h1>");
    html.Append("<p class=\"lead\">Tessera is a .NET library of validation, reference-data and formatting utilities ");
    html.Append("for payment and business applications, developed by Kalyxo. This reference is generated from the ");
    html.Append($"source code of version {Encode(version)}.</p>");

    html.Append("<div class=\"note\"><strong>Before you rely on it.</strong> VAT numbers are checked offline: a number can ");
    html.Append("be well-formed and still not be assigned to a company. Business days count weekends only, not public ");
    html.Append("holidays. Country and region names are in French. <code>CryptographyUtils</code> has not been through a ");
    html.Append("security review: do not use it to protect secrets.</div>");

    html.Append("<label class=\"search\"><span>Search a class or a method</span>");
    html.Append("<input id=\"search\" type=\"search\" autocomplete=\"off\" placeholder=\"IsValidIban, currency, phone…\"></label>");
    html.Append("<ul id=\"results\" class=\"results\" hidden></ul>");

    html.Append("<h2>Classes</h2><ul class=\"types\">");
    foreach (var type in types)
    {
        var count = Methods(type).Count + type.GetProperties(Declared).Length + type.GetFields(Declared).Count(field => !field.IsSpecialName);
        html.Append($"<li><a href=\"{FileName(type)}\"><span class=\"name\">{Encode(type.Name)}</span>");
        html.Append($"<span class=\"count\">{count} members</span></a>");
        html.Append($"<p>{Encode(docs.PlainSummary(DocIds.OfType(type)))}</p></li>");
    }

    html.Append("</ul>");
    return html.ToString();
}

string TypePage(Type type)
{
    var html = new StringBuilder();
    html.Append("<p class=\"crumb\"><a href=\"index.html\">Reference</a> / ").Append(Encode(type.Namespace ?? "")).Append("</p>");
    html.Append($"<h1>{Encode(type.Name)} <span class=\"kind\">{Kind(type)}</span></h1>");
    html.Append("<p class=\"lead\">").Append(Described(docs.Summary(DocIds.OfType(type)), type.Name)).Append("</p>");

    var remarks = docs.Remarks(DocIds.OfType(type));
    if (remarks.Length > 0)
        html.Append("<div class=\"note\">").Append(remarks).Append("</div>");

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
        html.Append("<nav class=\"toc\"><h2>Methods</h2><ul>");
        foreach (var name in methods.Select(method => method.Name).Distinct())
            html.Append($"<li><a href=\"#{Encode(name)}\">{Encode(name)}</a></li>");
        html.Append("</ul></nav>");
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
    html.Append("<pre><code>").Append(Encode(signature)).Append("</code></pre>");
    html.Append("<p>").Append(Described(docs.Summary(id), type.Name + "." + name)).Append("</p>");

    var described = parameters.Select(parameter => (parameter.Name!, Text: docs.Param(id, parameter.Name!))).Where(p => p.Text.Length > 0).ToList();
    if (described.Count > 0)
    {
        html.Append("<dl>");
        foreach (var (parameterName, text) in described)
            html.Append("<dt><code>").Append(Encode(parameterName)).Append("</code></dt><dd>").Append(text).Append("</dd>");
        html.Append("</dl>");
    }

    var returns = docs.Returns(id);
    if (returns.Length > 0)
        html.Append("<p class=\"returns\"><strong>Returns.</strong> ").Append(returns).Append("</p>");

    var remarks = docs.Remarks(id);
    if (remarks.Length > 0)
        html.Append("<div class=\"note\">").Append(remarks).Append("</div>");

    html.Append("</section>");

    if (firstOfName)
        searchIndex.Add(new { n = type.Name + "." + name, u = FileName(type) + "#" + name, s = docs.PlainSummary(id) });

    return html.ToString();
}

string Page(string title, string body)
{
    return $"""
        <!doctype html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{Encode(title)} · Tessera</title>
        <meta name="description" content="Reference of the Tessera library by Kalyxo: validation, countries and currencies, phone numbers, payment QR codes, dates and amounts.">
        <link rel="stylesheet" href="style.css">
        <link rel="icon" href="favicon.svg" type="image/svg+xml">
        </head>
        <body>
        <header class="top"><a class="brand" href="index.html">Tessera<span>by Kalyxo</span></a><span class="version">v{Encode(version)}</span></header>
        <main>{body}</main>
        <footer>Generated from the source code of Tessera {Encode(version)}. © Kalyxo.</footer>
        <script src="search.js" defer></script>
        </body>
        </html>
        """;
}
